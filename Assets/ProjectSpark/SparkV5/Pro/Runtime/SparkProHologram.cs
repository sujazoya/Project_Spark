using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ProjectSpark.AAAArchitecture;
using ProjectSpark.Gameplay;
namespace ProjectSpark.SparkV5.Pro
{
    // Displays only registered static mesh geometry; never instantiates gameplay components, colliders or scripts.
    [DisallowMultipleComponent]
    public sealed class SparkProHologram : MonoBehaviour
    {
        [Serializable]
        public sealed class TeachingModel
        {
            public string id;
            // Kept for manually authored local library entries and migration compatibility.
            public GameObject model;
            public string description;
            public string resourceKey;
            public bool IsRegistered => model || !string.IsNullOrWhiteSpace(resourceKey);

            internal GameObject ResolveModel()
            {
                if (model) return model;
                if (string.IsNullOrWhiteSpace(resourceKey)) return null;
                var link = Resources.Load<SparkProTeachingModelLink>(resourceKey);
                return link ? link.Model : null;
            }
        }
        [SerializeField] Transform projectionAnchor;
        [SerializeField] TeachingModel[] library=Array.Empty<TeachingModel>();
        [SerializeField] Material overrideMaterial;
        [SerializeField,Range(.15f,2)] float displaySize=.65f;
        [SerializeField] bool rotate=true;
        [SerializeField,Range(0,90)] float rotationSpeed=18;
        public string CurrentId {get;private set;}="";
        Transform displayed;
        Transform pooledRoot;
        const int RetainedParts = 32;
        readonly Stack<MeshRenderer> idleParts = new Stack<MeshRenderer>();

        private void OnEnable() => Application.lowMemory += TrimIdleParts;

        private Transform AcquireRoot()
        {
            if (!pooledRoot) pooledRoot = new GameObject("SparkTeachingProjection").transform;
            pooledRoot.SetParent(projectionAnchor ? projectionAnchor : transform, false);
            pooledRoot.localPosition = Vector3.zero;
            pooledRoot.localRotation = Quaternion.identity;
            pooledRoot.localScale = Vector3.one;
            pooledRoot.gameObject.SetActive(true);
            return pooledRoot;
        }
        private MeshRenderer AcquirePart(string partName)
        {
            MeshRenderer renderer = null;
            while (idleParts.Count > 0 && !renderer) renderer = idleParts.Pop();
            if (!renderer)
            {
                var node = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
                node.SetActive(false);
                renderer = node.GetComponent<MeshRenderer>();
            }
            renderer.gameObject.name = partName;
            renderer.transform.SetParent(displayed, false);
            renderer.enabled = true;
            return renderer;
        }
        private void ReleasePart(Renderer value)
        {
            var renderer = value as MeshRenderer;
            if (!renderer) return;
            renderer.gameObject.SetActive(false);
            renderer.SetPropertyBlock(null);
            renderer.sharedMaterials = Array.Empty<Material>();
            renderer.GetComponent<MeshFilter>().sharedMesh = null;
            if (idleParts.Count < RetainedParts) idleParts.Push(renderer);
            else Destroy(renderer.gameObject);
        }
        private void TrimIdleParts()
        {
            while (idleParts.Count > 0)
            {
                var renderer = idleParts.Pop();
                if (renderer) Destroy(renderer.gameObject);
            }
            if (!displayed && pooledRoot)
            {
                Destroy(pooledRoot.gameObject);
                pooledRoot = null;
                terminalMarker = null;
            }
        }

        SparkProTeachingLibrary generatedLibrary;
        readonly List<Renderer> parts = new List<Renderer>();
        readonly List<Vector3> terminalPositions = new List<Vector3>();
        readonly List<string> terminalNames = new List<string>();
        Vector3 homeScale;
        LineRenderer terminalMarker;
        Material markerMaterial;
        MaterialPropertyBlock highlight;
        int part = -1, terminal = -1;
        bool isolated;
        float zoom = 1;
        RectTransform controls;
        TMP_Text selectedPart;
        Button terminalButton, isolateButton;

        // No teaching library or model load during Awake. Listing loads metadata only.
        private IEnumerable<TeachingModel> Models()
        {
            foreach (var entry in library ?? Array.Empty<TeachingModel>()) yield return entry;
            if (!generatedLibrary)
                generatedLibrary = Resources.Load<SparkProTeachingLibrary>("SparkProTeachingLibrary");
            if (generatedLibrary && generatedLibrary.models != null)
                foreach (var entry in generatedLibrary.models)
                    yield return entry;
        }

        public string DescribeLibrary()
        {
            var names = new List<string>();
            foreach (var item in Models())
                if (item != null && item.IsRegistered && !string.IsNullOrWhiteSpace(item.id))
                    names.Add(item.id);
            return names.Count == 0 ? "No authored teaching models are registered." : string.Join(", ", names);
        }

        public bool Show(string id, out string description)
        {
            description = "";
            if (string.IsNullOrWhiteSpace(id)) return false;
            TeachingModel record = null;
            GameObject sourceModel = null;
            string requested = id.Trim();
            foreach (var item in Models())
            {
                if (item == null || !item.IsRegistered ||
                    !string.Equals(item.id, requested, StringComparison.OrdinalIgnoreCase)) continue;
                sourceModel = item.ResolveModel();
                if (sourceModel) { record = item; break; }
            }
            if (record == null || !sourceModel) return false;
            // Only the selected model is acquired. No source-model or link reference is retained
            // in runtime metadata; projection renderers own their meshes/materials until Clear().
            Clear();
            try
            {
                displayed = AcquireRoot();
                var meshes = sourceModel.GetComponentsInChildren<MeshFilter>(true);
                Bounds bound = default;
                bool any = false;
                foreach (var mesh in meshes)
                {
                    if (!mesh.sharedMesh) continue;
                    var sourceRenderer = mesh.GetComponent<MeshRenderer>();
                    if (!sourceRenderer) continue;
                    var destination = AcquirePart(mesh.name);
                    // Track immediately so an incomplete projection is cleaned up on failure.
                    parts.Add(destination);
                    var node = destination.gameObject;
                    Matrix4x4 matrix = sourceModel.transform.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
                    node.transform.localPosition = matrix.GetColumn(3);
                    node.transform.localRotation = matrix.rotation;
                    node.transform.localScale = matrix.lossyScale;
                    node.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                    var materials = sourceRenderer.sharedMaterials;
                    if (overrideMaterial)
                        for (int i = 0; i < materials.Length; i++) materials[i] = overrideMaterial;
                    destination.sharedMaterials = materials;
                    destination.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    destination.receiveShadows = false;
                    node.SetActive(true);
                    if (!any) { bound = destination.bounds; any = true; }
                    else bound.Encapsulate(destination.bounds);
                }
                if (!any) { Clear(); return false; }
                // Preserve native projection normalization and terminal positions.
                float size = Mathf.Max(bound.size.x, bound.size.y, bound.size.z);
                if (size < .00001f) { Clear(); return false; }
                Vector3 center = displayed.InverseTransformPoint(bound.center);
                foreach (var renderer in parts) renderer.transform.localPosition -= center;
                displayed.localScale *= displaySize / size;
                homeScale = displayed.localScale;
                foreach (var pin in sourceModel.GetComponentsInChildren<SparkTerminal>(true))
                {
                    terminalPositions.Add(sourceModel.transform.InverseTransformPoint(pin.transform.position) - center);
                    terminalNames.Add(pin.name);
                }
                CurrentId = record.id;
                RefreshControls();
                description = string.IsNullOrWhiteSpace(record.description)
                    ? "Showing the registered teaching model " + record.id + "." : record.description;
                return true;
            }
            catch
            {
                Clear();
                throw;
            }
        }
        public void Clear()
        {
            if (terminalMarker) terminalMarker.enabled = false;
            if (displayed) displayed.gameObject.SetActive(false);
            foreach (var renderer in parts) ReleasePart(renderer);
            displayed = null;
            // Keep only empty visual shells; do not retain source mesh/material references.
            if (pooledRoot) pooledRoot.SetParent(transform, false);
            CurrentId = "";
            parts.Clear();
            terminalPositions.Clear();
            terminalNames.Clear();
            part = terminal = -1;
            isolated = false;
            zoom = 1;
            RefreshControls();
        }

        public void Zoom(float multiplier)
        {
            if (!displayed) return;
            zoom = Mathf.Clamp(zoom * multiplier, .6f, 2.2f);
            displayed.localScale = homeScale * zoom;
        }

        public void ResetView()
        {
            if (!displayed) return;
            displayed.localRotation = Quaternion.identity;
            zoom = 1;
            displayed.localScale = homeScale;
            part = terminal = -1;
            isolated = false;
            if (terminalMarker) terminalMarker.enabled = false;
            UpdateParts();
        }

        public void HighlightNextPart()
        {
            if (parts.Count == 0) return;
            part = (part + 1) % parts.Count;
            UpdateParts();
        }

        public void ToggleIsolation()
        {
            if (parts.Count == 0) return;
            if (part < 0) part = 0;
            isolated = !isolated;
            UpdateParts();
        }

        private void UpdateParts()
        {
            highlight ??= new MaterialPropertyBlock();
            var color = new Color(.26f, .98f, 1f);
            highlight.SetColor("_BaseColor", color);
            highlight.SetColor("_Color", color);
            highlight.SetColor("_EmissionColor", color * .6f);
            for (int i = 0; i < parts.Count; i++)
            {
                parts[i].enabled = !isolated || i == part;
                parts[i].SetPropertyBlock(i == part ? highlight : null);
            }
            RefreshControls();
        }

        public void HighlightNextTerminal()
        {
            if (!displayed || terminalPositions.Count == 0) return;
            terminal = (terminal + 1) % terminalPositions.Count;
            if (!terminalMarker)
            {
                var node = new GameObject("Teaching terminal marker", typeof(LineRenderer));
                node.transform.SetParent(displayed, false);
                terminalMarker = node.GetComponent<LineRenderer>();
                terminalMarker.useWorldSpace = false;
                terminalMarker.loop = true;
                terminalMarker.positionCount = 24;
                terminalMarker.widthMultiplier = .005f;
                terminalMarker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!markerMaterial)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader)
                    {
                        markerMaterial = new Material(shader) { color = Color.cyan };
                        if (markerMaterial.HasProperty("_BaseColor"))
                            markerMaterial.SetColor("_BaseColor", Color.cyan);
                    }
                }
                if (markerMaterial) terminalMarker.sharedMaterial = markerMaterial;
            }
            float radius = .028f / Mathf.Max(.00001f, Mathf.Abs(displayed.lossyScale.x));
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI * 2 / 24;
                terminalMarker.SetPosition(i, terminalPositions[terminal] + radius * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0));
            }
            terminalMarker.enabled = true;
            RefreshControls();
        }

        internal void AttachControls(RectTransform canvas)
        {
            if (controls) return;
            controls = SparkAAAUIFactory.Rect("Teaching projection controls", canvas);
            SparkProLivePanel.Anchor(controls, .5f, 0, .5f, 0, -300, 20, 300, 102);
            SparkAAAUIFactory.Image(controls, new Color32(11, 27, 39, 247));
            SparkAAAUIFactory.Vertical(controls, 6, 3);
            selectedPart = SparkAAAUIFactory.Text("Teaching selection", controls, "", 16, SparkAAAUIFactory.Ink, 25, true);
            var row = SparkAAAUIFactory.Rect("Controls", controls);
            SparkAAAUIFactory.Size(row, -1, 37);
            SparkAAAUIFactory.Horizontal(row, 0, 4);
            SparkProLivePanel.MakeButton(row, "Rotate", "Rotate", out _, () => SetRotation(!rotate));
            SparkProLivePanel.MakeButton(row, "Zoom out", "Zoom -", out _, () => Zoom(.8f));
            SparkProLivePanel.MakeButton(row, "Zoom in", "Zoom +", out _, () => Zoom(1.25f));
            SparkProLivePanel.MakeButton(row, "Highlight", "Part", out _, HighlightNextPart);
            terminalButton = SparkProLivePanel.MakeButton(row, "Terminals", "Terminal", out _, HighlightNextTerminal);
            isolateButton = SparkProLivePanel.MakeButton(row, "Isolate", "Isolate", out _, ToggleIsolation);
            SparkProLivePanel.MakeButton(row, "Reset", "Reset", out _, ResetView);
            SparkProLivePanel.MakeButton(row, "Close", "Close", out _, Clear);
            RefreshControls();
        }

        private void RefreshControls()
        {
            if (!controls) return;
            controls.gameObject.SetActive(displayed);
            if (!displayed) return;
            selectedPart.text = terminal >= 0 ? CurrentId + "  /  " + terminalNames[terminal] :
                part >= 0 ? CurrentId + "  /  " + parts[part].name : CurrentId + "  /  Teaching model";
            terminalButton.interactable = terminalPositions.Count > 0;
            isolateButton.interactable = parts.Count > 1;
        }
        public void SetRotation(bool enabled){rotate=enabled;}
        void Update(){if(displayed&&rotate)displayed.Rotate(Vector3.up,rotationSpeed*Time.deltaTime,Space.Self);}
        void OnDisable()
        {
            Application.lowMemory -= TrimIdleParts;
            Clear();
            TrimIdleParts();
        }
        void OnDestroy()
        {
            Application.lowMemory -= TrimIdleParts;
            if (pooledRoot) Destroy(pooledRoot.gameObject);
            if (markerMaterial) Destroy(markerMaterial);
            if (controls) Destroy(controls.gameObject);
        }
    }
}
