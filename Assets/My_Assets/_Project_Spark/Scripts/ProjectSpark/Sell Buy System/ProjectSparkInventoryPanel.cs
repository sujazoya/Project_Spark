using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Gameplay;

namespace ProjectSpark.UI
{
    [DisallowMultipleComponent]
    public sealed class ProjectSparkInventoryPanel : MonoBehaviour
    {
        [SerializeField] private SparkEconomyService economy;
        [SerializeField] private SparkPurchasedComponentSpawner spawner;
        [Header("HUD Drawer")]
        [SerializeField] private ProjectSparkShopHUDDrawer hudDrawer;
        [SerializeField] private bool startVisible = false;
        [SerializeField] private bool showUnowned = false;
        [Header("Panel Visibility")]
        [SerializeField] private GameObject backdrop;
        [Header("Panel Navigation")]
[SerializeField]
private ProjectSparkShopRuntime shopPanel;

        private TMP_Text coinBalance, diamondBalance, selectedName, selectedCount, status;
        private Image selectedIcon;
        private Button deliverButton;
        private TMP_InputField search;
        private Transform content;
        private GameObject cardTemplate;
        private string selectedId;
        private readonly List<GameObject> cards = new List<GameObject>();
        private SparkEconomyService subscribed;
        private bool ready;

        public RectTransform GestureVisual => transform.Find("Backdrop/InventoryWindow") as RectTransform;
        public bool GestureNativeReady => ready && isActiveAndEnabled && backdrop && backdrop.activeInHierarchy;

        private void Awake()
        {
                    if (backdrop == null)
        {
            Transform t = transform.Find("Backdrop");
            if (t != null)
                backdrop = t.gameObject;
        }
            Transform window = transform.Find("Backdrop/InventoryWindow");
            if (window == null) { Debug.LogError("[Inventory] Generated hierarchy missing.", this); return; }
            Transform header = window.Find("Header");
            Transform body = window.Find("Body");
            Transform details = body != null ? body.Find("Details") : null;
            content = body != null ? body.Find("ItemScroll/Viewport/Content") : null;
            if (header == null || details == null || content == null) { Debug.LogError("[Inventory] Panel references missing.", this); return; }
            coinBalance = FindText(header, "CoinBalance");
            diamondBalance = FindText(header, "DiamondBalance");
            selectedName = FindText(details, "SelectedName");
            selectedCount = FindText(details, "SelectedCount");
            status = FindText(details, "StatusText");
            selectedIcon = details.Find("SelectedIcon")?.GetComponent<Image>();
            deliverButton = details.Find("DeliverButton")?.GetComponent<Button>();
            search = body.Find("Search")?.GetComponent<TMP_InputField>();
            cardTemplate = content.Find("ItemCardTemplate")?.gameObject;
            if (cardTemplate == null) { Debug.LogError("[Inventory] ItemCardTemplate missing.", this); return; }
            cardTemplate.SetActive(false);
            if (deliverButton != null) deliverButton.onClick.AddListener(DeliverSelected);
            if (search != null) search.onValueChanged.AddListener(_ => Refresh());
            Button close = header.Find("CloseButton")?.GetComponent<Button>();
            if (close != null) close.onClick.AddListener(Hide);
            ready = true;
           if (backdrop != null)
            backdrop.SetActive(startVisible);
        }

        private void OnEnable() { ResolveAndBind(); Refresh(); }
        private void Start() { ResolveAndBind(); Refresh(); }
        private void OnDisable() { Unbind(); }
        private void OnDestroy() { Unbind(); }

        private void ResolveAndBind()
        {
            if (economy == null) economy = SparkEconomyService.Instance;
            if (spawner == null) spawner = FindFirstObjectByType<SparkPurchasedComponentSpawner>();
            if (economy == subscribed) return;
            Unbind();
            subscribed = economy;
            if (subscribed != null) subscribed.Changed += Refresh;
        }

        private void Unbind()
        {
            if (subscribed != null) subscribed.Changed -= Refresh;
            subscribed = null;
        }

       

public void Show()
{
    if (backdrop == null)
        backdrop = transform.Find("Backdrop")?.gameObject;

    if (backdrop == null)
        return;

    // Hide Shop before opening Inventory.
    if (shopPanel == null)
    {
        shopPanel =
            FindFirstObjectByType<ProjectSparkShopRuntime>(
                FindObjectsInactive.Include);
    }

    if (shopPanel != null)
        shopPanel.Hide();

    ResolveAndBind();

    backdrop.SetActive(true);
    Refresh();

    CloseHUDDrawer();
}


public void Hide()
{
    if (backdrop != null)
        backdrop.SetActive(false);
}

public void Toggle()
{
    if (backdrop == null)
        return;

    if (backdrop.activeSelf)
        Hide();
    else
        Show();
}

        sealed class CardBinding
        {
            public string id;
            public TMP_Text label,count;
            public Image icon;
        }
        readonly List<CardBinding> bindings=new List<CardBinding>();
        public void Refresh()
        {
            if (!ready || (backdrop && !backdrop.activeSelf)) return;
            if (economy == null) economy = SparkEconomyService.Instance;
            if (coinBalance != null) coinBalance.text = "COINS  " + (economy != null ? economy.Coins.ToString("N0") : "—");
            if (diamondBalance != null) diamondBalance.text = "DIAMONDS  " + (economy != null ? economy.Diamonds.ToString("N0") : "—");
            int slot=0;
            if(economy==null || economy.Catalog==null || economy.Catalog.Items==null)
                foreach(var card in cards)if(card)card.SetActive(false);
            if (economy == null || economy.Catalog == null) { SetStatus("Assign EconomyRoot and a catalog."); UpdateDetails(); return; }
            string term = search != null ? search.text.Trim() : "";
            bool selectedStillAvailable = false;
            SparkEconomyCatalog.Item[] entries = economy.Catalog.Items;
            if (entries == null) { UpdateDetails(); return; }
            foreach (SparkEconomyCatalog.Item entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.id)) continue;
                int owned = economy.GetItemCount(entry.id);
                if (!showUnowned && owned <= 0) continue;
                if (term.Length > 0 && (entry.displayName == null || entry.displayName.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) && entry.id.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (entry.id == selectedId) selectedStillAvailable = true;
                if(slot==cards.Count){
                    var instance=Instantiate(cardTemplate,content);
                    var binding=new CardBinding {
                        label=FindText(instance.transform,"Name"),
                        count=FindText(instance.transform,"Count"),
                        icon=instance.transform.Find("Icon")?.GetComponent<Image>()
                    };
                    if(instance.TryGetComponent<Button>(out var action))
                        action.onClick.AddListener(()=>Select(binding.id));
                    cards.Add(instance);bindings.Add(binding);
                }
                var row=bindings[slot];
                var view=cards[slot++];
                row.id=entry.id;view.name="Owned_"+entry.id;
                if(row.label)row.label.text=entry.displayName;
                if(row.count)row.count.text="OWNED ×"+owned;
                if(row.icon){row.icon.sprite=entry.icon;row.icon.enabled=entry.icon!=null;}
                view.SetActive(true);
            }
            for(;slot<cards.Count;slot++){
                cards[slot].SetActive(false);
                bindings[slot].id=null;
                if(bindings[slot].icon)bindings[slot].icon.sprite=null;
            }
            if (!selectedStillAvailable)
            {
                selectedId = null;
                foreach (SparkEconomyCatalog.Item entry in entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.id)) continue;
                    if (!showUnowned && economy.GetItemCount(entry.id) <= 0) continue;
                    if (term.Length > 0 && (entry.displayName == null || entry.displayName.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) && entry.id.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    selectedId = entry.id;
                    break;
                }
            }
            UpdateDetails();
        }

        public void Select(string itemId) { selectedId = itemId; SetStatus(""); UpdateDetails(); }

        public void DeliverSelected()
        {
            ResolveAndBind();
            if (spawner == null) { SetStatus("Purchased component spawner missing."); return; }
            if (string.IsNullOrWhiteSpace(selectedId)) { SetStatus("Choose an owned component."); return; }
            bool placed = spawner.TryPlaceOwnedItem(selectedId);
            Refresh();
            SetStatus(placed ? "Delivered to shelf storage." : "Delivery failed. Check stock, prefab and free shelf slot.");            
            
        }

        private void UpdateDetails()
        {
            SparkEconomyCatalog.Item entry = economy != null && economy.Catalog != null ? economy.Catalog.Find(selectedId) : null;
            int count = entry != null ? economy.GetItemCount(selectedId) : 0;
            if (selectedName != null) selectedName.text = entry != null ? entry.displayName : "SELECT A COMPONENT";
            if (selectedCount != null) selectedCount.text = entry != null ? "Owned: " + count : "No items available";
            if (selectedIcon != null) { selectedIcon.sprite = entry != null ? entry.icon : null; selectedIcon.enabled = selectedIcon.sprite != null; }
            if (deliverButton != null) deliverButton.interactable = entry != null && entry.prefab != null && count > 0;
        }

        private void SetStatus(string value) { if (status != null) status.text = value; }
        private static TMP_Text FindText(Transform parent, string path) => parent.Find(path)?.GetComponent<TMP_Text>();

         public void OpenShop()
        {
            if (shopPanel == null)
            {
                shopPanel =
                    FindFirstObjectByType<ProjectSparkShopRuntime>(
                        FindObjectsInactive.Include);
            }

            if (shopPanel == null)
            {
                Debug.LogWarning(
                    "[Inventory] Shop panel not found.", this);
                return;
            }

            Hide();
            shopPanel.Show();
            CloseHUDDrawer();
        }
        private void CloseHUDDrawer()
        {
            if (hudDrawer == null)
            {
                hudDrawer =
                    FindFirstObjectByType<ProjectSparkShopHUDDrawer>(
                        FindObjectsInactive.Include);
            }

            if (hudDrawer != null)
                hudDrawer.Close();
        }
    }
}
