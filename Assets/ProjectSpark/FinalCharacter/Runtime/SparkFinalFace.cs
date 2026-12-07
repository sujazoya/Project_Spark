using UnityEngine;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.Gameplay;
using ProjectSpark.Measurement;
namespace ProjectSpark.FinalCharacter
{
    [DefaultExecutionOrder(2010)]
    public sealed class SparkFinalFace : MonoBehaviour
    {
        public SparkProCharacter character;
        SparkFinalFaceSignals signals;
        public Renderer display;
        public SparkNativeWireCinematic cinematic;
        public bool showActionIndicator=true;
        public bool previewViseme; public SparkMouth mouthShape=SparkMouth.Ah;
        public bool preview;
        public SparkState previewState;
        [Range(0,1)] public float previewMouth=.6f;
        public SparkState RenderedState { get; private set; }
        public enum Activity { Idle, Listening, Thinking, Teaching, Explaining, Analyzing, Scanning, Working, Gripping, Connecting, Measuring, MeasurementRejected, Blocked, Cancelled, Recovering, Warning, ElectricalFault, Objective, Complete, AwaitingConfirmation }
        internal SparkNexusPanel PlayerWorkflow { get; set; }
        public Activity RenderedActivity { get; private set; }
        public bool RenderedPlayback { get; private set; }
        public float RenderedMouthOpening => mouth;
        public const int W = 160, H = 96;
        Texture2D texture;
        Color32[] pixels;
        MaterialPropertyBlock block;
        LineRenderer nativeMouth;
        float nextMouthLookup, speechWidth = 22f, speechHeight = 2f;
        readonly float[] audioSamples = new float[256];
        float next, lastDraw, blinkAt, mouth, gazeX, gazeY;
        float eyeHeight = 31f, browLift = 7f;
        SparkProExecutive executive;
        SparkEngineeringControlHub engineering;
        LevelGamePlayManager manager;
        SparkMeasurementSystem measurement;
        SparkMultimeter meter;
        SparkLevelDefinition level;
        int objectives;
        float objectiveUntil, measurementAt, measurementUntil, outcomeUntil;
        bool latestMeasurementValid;
        SparkMultimeterDisplayState lastMeterState;
        SparkEngineeringControlHub.ExecutionPhase previousPhase;
        static readonly Color32 Cyan=new Color32(28,205,255,255), Green=new Color32(86,255,126,255), Amber=new Color32(255,165,44,255), Red=new Color32(255,65,45,255);
        static readonly int FaceTexture = Shader.PropertyToID("_FaceTex");
        static readonly int FaceReady = Shader.PropertyToID("_FaceReady");

        void Awake()
        {
            signals = GetComponent<SparkFinalFaceSignals>();
            if (!cinematic) cinematic = GetComponent<SparkNativeWireCinematic>();
            executive = GetComponent<SparkProExecutive>();
            engineering = GetComponent<SparkEngineeringControlHub>();
            EnsureDisplayBuffer();
            blinkAt = Time.unscaledTime + 2f;
        }

        private void EnsureDisplayBuffer()
        {
            if (!texture) texture = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "Spark visor display", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            pixels ??= new Color32[W * H];
            block ??= new MaterialPropertyBlock();
        }
        void OnDisable()
        {
            if (measurement) measurement.ReadingProduced -= MeasurementProduced;
            if (meter) meter.ReadingChanged -= MeterReadingChanged;
            measurement = null;
            meter = null;
            manager = null;
        }
        void OnDestroy(){if(texture)Destroy(texture);}
        void MeasurementProduced(SparkMeasurementReading reading)
        {
            latestMeasurementValid=reading.Valid;
            measurementAt=Time.unscaledTime;
            measurementUntil=measurementAt+1.4f;
        }
        private void MeterReadingChanged(SparkMultimeterReading reading)
        {
            if (lastMeterState == reading.State) return;
            lastMeterState = reading.State;
            if (!meter || !meter.IsPowered || reading.State is SparkMultimeterDisplayState.Ready or SparkMultimeterDisplayState.Off)
                return;
            latestMeasurementValid = reading.Valid;
            measurementAt = Time.unscaledTime;
            measurementUntil = measurementAt + 1.4f;
        }
        Activity ResolveActivity(SparkState state, float now)
        {
            var active = executive ? executive.ActiveLevelManager : null;
            if (active != manager)
            {
                if (measurement) measurement.ReadingProduced -= MeasurementProduced;
                if (meter) meter.ReadingChanged -= MeterReadingChanged;
                manager = active;
                measurement = manager ? manager.GetComponentInChildren<SparkMeasurementSystem>(true) : null;
                if (!measurement && manager)
                {
                    var options = FindObjectsByType<SparkMeasurementSystem>(FindObjectsSortMode.None);
                    foreach (var candidate in options)
                    {
                        if (candidate.gameObject.scene != manager.gameObject.scene) continue;
                        if (measurement) { measurement = null; break; }
                        measurement = candidate;
                    }
                }
                if (measurement) measurement.ReadingProduced += MeasurementProduced;
                meter = null;
                if (manager)
                {
                    foreach (var candidate in FindObjectsByType<SparkMultimeter>(FindObjectsSortMode.None))
                    {
                        if (candidate.gameObject.scene != manager.gameObject.scene) continue;
                        if (meter) { meter = null; break; }
                        meter = candidate;
                    }
                    if (meter)
                    {
                        lastMeterState = meter.CurrentReading.State;
                        meter.ReadingChanged += MeterReadingChanged;
                    }
                }
                level = null;
                measurementUntil = 0f;
            }
            if (manager && manager.ActiveLevel != level)
            {
                level = manager.ActiveLevel;
                objectives = manager.SatisfiedTargetCount;
                objectiveUntil = outcomeUntil = measurementUntil = 0f;
                if (engineering) previousPhase = engineering.Phase;
            }
            if (level && engineering && previousPhase != engineering.Phase)
            {
                previousPhase = engineering.Phase;
                outcomeUntil = now + 2.2f;
            }
            if (manager && manager.HasCurrentElectricalEvaluation)
            {
                int completed = manager.SatisfiedTargetCount;
                if (completed > objectives) objectiveUntil = now + 1.5f;
                objectives = completed;
                if (manager.SourceShorted || manager.TargetShorted || manager.Overloaded) return Activity.ElectricalFault;
                if (manager.IsFailed) return Activity.Blocked;
            }
            if (character && character.WarningActive) return Activity.Warning;
            if (cinematic && cinematic.IsPerforming)
                return cinematic.Stage switch
                {
                    SparkNativeWireCinematic.CableStage.Grip or SparkNativeWireCinematic.CableStage.GripClosure or
                    SparkNativeWireCinematic.CableStage.GripVerified => Activity.Gripping,
                    SparkNativeWireCinematic.CableStage.Aligning or SparkNativeWireCinematic.CableStage.PreInsert or
                    SparkNativeWireCinematic.CableStage.Inserting or SparkNativeWireCinematic.CableStage.Attached => Activity.Connecting,
                    SparkNativeWireCinematic.CableStage.Retracting or SparkNativeWireCinematic.CableStage.Release => Activity.Recovering,
                    _ => Activity.Working
                };
            if (level && now < outcomeUntil && previousPhase == SparkEngineeringControlHub.ExecutionPhase.Cancelled) return Activity.Cancelled;
            if (level && now < outcomeUntil && previousPhase == SparkEngineeringControlHub.ExecutionPhase.Failed) return Activity.Blocked;
            if (!preview && PlayerWorkflow && PlayerWorkflow.Workflow is { } workflow)
            {
                if (workflow.Stage == NexusStage.AwaitingApproval) return Activity.AwaitingConfirmation;
                if (now < workflow.StageChangedAt + 2.2f &&
                    !(now < measurementUntil && measurementAt > workflow.StageChangedAt))
                {
                    if (workflow.Stage == NexusStage.Cancelled) return Activity.Cancelled;
                    if (workflow.Stage is NexusStage.Failed or NexusStage.TimedOut or NexusStage.Unknown) return Activity.Blocked;
                }
            }
            if (!preview && signals && signals.Current == SparkFinalFaceSignals.Signal.Blocked) return Activity.Blocked;
            if (now < measurementUntil) return latestMeasurementValid ? Activity.Measuring : Activity.MeasurementRejected;
            if (manager && manager.HasCurrentElectricalEvaluation && manager.IsCompleted) return Activity.Complete;
            if (now < objectiveUntil) return Activity.Objective;
            return state switch
            {
                SparkState.Listening => Activity.Listening,
                SparkState.Thinking or SparkState.Waiting => Activity.Thinking,
                SparkState.Teaching => Activity.Teaching,
                SparkState.Speaking => Activity.Explaining,
                SparkState.Diagnosing => Activity.Analyzing,
                SparkState.Examining or SparkState.Observing => Activity.Scanning,
                SparkState.Warning => Activity.Warning,
                _ => Activity.Idle
            };
        }
        void LateUpdate()
        {
            float now = Time.unscaledTime;
            if (!display || now < next) return;
            EnsureDisplayBuffer();
            float step = Mathf.Clamp(now - lastDraw, .015f, .1f);
            lastDraw = now;
            next = now + 1f / 30f;
            System.Array.Clear(pixels, 0, pixels.Length);

            SparkState state = preview ? previewState : character ? character.State : SparkState.Idle;
            if (!preview && signals)
            {
                state = signals.Current switch
                {
                    SparkFinalFaceSignals.Signal.Critical or SparkFinalFaceSignals.Signal.Warning => SparkState.Warning,
                    SparkFinalFaceSignals.Signal.Blocked or SparkFinalFaceSignals.Signal.Question => SparkState.Thinking,
                    SparkFinalFaceSignals.Signal.Measurement => SparkState.Diagnosing,
                    SparkFinalFaceSignals.Signal.VerifiedSuccess => SparkState.Success,
                    SparkFinalFaceSignals.Signal.Working => SparkState.Examining,
                    _ => state,
                };
            }
            RenderedActivity = ResolveActivity(state, now);
            if (RenderedActivity is Activity.Warning or Activity.ElectricalFault)
                state = SparkState.Warning;
            else if (!preview && RenderedActivity is (Activity.Complete or Activity.Objective))
                state = SparkState.Success;
            RenderedState = state;

            bool talking = state != SparkState.Warning && (preview ? state == SparkState.Speaking :
                character && character.Voice && character.Voice.isPlaying);
            RenderedPlayback = talking && !preview;
            UpdateSpeech(talking, now, step);
            UpdateGaze(step);

            Color32 tint = state switch
            {
                SparkState.Warning => Red,
                SparkState.Success => Green,
                _ when RenderedActivity is Activity.Blocked or Activity.MeasurementRejected or Activity.AwaitingConfirmation or Activity.Cancelled => Amber,
                _ => Cyan,
            };
            DrawEyesAndBrows(state, now, step, tint);
            DrawMouth(state, talking, now, tint);
            DrawActivityIndicator();

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            display.GetPropertyBlock(block);
            block.SetTexture(FaceTexture, texture);
            block.SetFloat(FaceReady, 1f);
            display.SetPropertyBlock(block);
        }

        private void UpdateGaze(float step)
        {
            Vector3 direction = Vector3.zero;
            var target = character ? character.VisualFocusTarget : null;
            if (target)
                direction = display.transform.InverseTransformDirection(
                    (target.position - display.bounds.center).normalized);
            float blend = 1f - Mathf.Exp(-10f * step);
            gazeX = Mathf.Lerp(gazeX, Mathf.Clamp(direction.x * 10f, -8f, 8f), blend);
            gazeY = Mathf.Lerp(gazeY, Mathf.Clamp(direction.y * 9f, -4f, 4f), blend);
        }

        private void UpdateSpeech(bool talking, float now, float step)
        {
            float amplitude = 0f;
            if (talking && preview) amplitude = previewMouth;
            else if (talking)
            {
                character.Voice.GetOutputData(audioSamples, 0);
                foreach (float sample in audioSamples) amplitude += sample * sample;
                amplitude = Mathf.Max(Mathf.Clamp01(Mathf.Sqrt(amplitude / audioSamples.Length) * 8f),
                    character.VisualVoiceOpening);
            }
            mouth = Mathf.Lerp(mouth, amplitude, 1f - Mathf.Exp(-(talking ? 19f : 22f) * step));

            float width = 24f - mouth * 7f;
            float height = 3f + mouth * 22f;
            if (talking && preview && previewViseme)
            {
                (width, height) = mouthShape switch
                {
                    SparkMouth.Rest or SparkMouth.MBP => (22f, 2.5f),
                    SparkMouth.Ee or SparkMouth.S => (29f, 7f),
                    SparkMouth.Oo or SparkMouth.Ooh => (15f, 19f),
                    SparkMouth.FV => (22f, 4f),
                    SparkMouth.Ai or SparkMouth.Eh => (27f, 12f),
                    _ => (20f, 18f),
                };
            }
            else if (talking && !preview)
            {
                if (!nativeMouth && now >= nextMouthLookup)
                {
                    nextMouthLookup = now + 1f;
                    var anchor = character.GetAnchor("MouthPivot");
                    if (anchor) nativeMouth = anchor.GetComponent<LineRenderer>();
                }
                // The hidden native visor still supplies the existing speech scheduler's viseme.
                if (nativeMouth && nativeMouth.positionCount == 32)
                {
                    float nativeWidth = Vector3.Distance(nativeMouth.GetPosition(0), nativeMouth.GetPosition(16));
                    float nativeHeight = Vector3.Distance(nativeMouth.GetPosition(8), nativeMouth.GetPosition(24));
                    if (nativeWidth > .000001f)
                    {
                        float ratio = nativeHeight / nativeWidth;
                        width = Mathf.Lerp(29f, 13f, Mathf.Clamp01((ratio - .06f) / 1.05f));
                        height = Mathf.Clamp(ratio * width, 3f, 24f);
                    }
                }
            }
            float blend = 1f - Mathf.Exp(-24f * step);
            speechWidth = Mathf.Lerp(speechWidth, width, blend);
            speechHeight = Mathf.Lerp(speechHeight, talking ? height : 2f, blend);
        }

        private void DrawEyesAndBrows(SparkState state, float now, float step, Color32 tint)
        {
            bool concerned = !preview && RenderedActivity is (Activity.MeasurementRejected or Activity.Blocked);
            float desiredHeight = state switch
            {
                SparkState.Thinking or SparkState.Waiting => 23f,
                SparkState.Diagnosing or SparkState.Examining => 19f,
                SparkState.Listening => 34f,
                SparkState.Warning => 11f,
                _ when concerned => 22f,
                _ when RenderedActivity == Activity.AwaitingConfirmation => 27f,
                _ => 31f,
            };
            float desiredBrow = state switch
            {
                SparkState.Listening or SparkState.Teaching => 8.5f,
                SparkState.Warning => 2.5f,
                _ when concerned => 4.2f,
                _ when RenderedActivity == Activity.AwaitingConfirmation => 10f,
                _ => 7f,
            };
            float blend = 1f - Mathf.Exp(-13f * step);
            eyeHeight = Mathf.Lerp(eyeHeight, desiredHeight, blend);
            browLift = Mathf.Lerp(browLift, desiredBrow, blend);
            float opening;
            if (!preview && character)
                opening = Mathf.Clamp01(character.VisualEyeOpening);
            else
            {
                float blinkAge = now - blinkAt;
                opening = blinkAge >= 0f && blinkAge <= .18f ? Mathf.Abs(2f * blinkAge / .18f - 1f) : 1f;
                if (blinkAge > .18f) blinkAt = now + Random.Range(2.6f, 4.8f);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float x = W * .5f + side * 37f + gazeX;
                float height = Mathf.Lerp(2.8f, eyeHeight, opening);
                float y = 46f + gazeY * .62f - (1f - opening) * eyeHeight * .17f;
                float width = 26f - side * gazeX * .13f;
                RoundedRect(x, y, width, height, Mathf.Min(8.5f, height * .5f), tint);
                float tilt = state == SparkState.Warning ? side * 5f :
                    concerned ? -side * 3f : state is SparkState.Thinking or SparkState.Waiting ? side * 2.6f : side * .85f;
                float browBase = 68f + gazeY * .35f + side * gazeX * .15f;
                CurvedBand(x + side * .9f, browBase, 38f, browLift, 5.8f, tilt, tint);
            }
        }

        private void DrawMouth(SparkState state, bool talking, float now, Color32 tint)
        {
            const float mouthCenter = 21f;
            if (talking)
            {
                RoundedRect(80f, mouthCenter, speechWidth, speechHeight,
                    Mathf.Min(speechWidth, speechHeight) * .43f, tint);
                return;
            }
            if (state == SparkState.Listening)
            {
                for (int i = -3; i <= 3; i++)
                {
                    float height = 2.8f + (4f - Mathf.Abs(i)) * Mathf.Abs(Mathf.Sin(now * 5f + i * .7f)) * 1.5f;
                    RoundedRect(80f + i * 4.6f, mouthCenter, 2.7f, height, 1.35f, tint);
                }
                return;
            }
            if (!preview && RenderedActivity is (Activity.MeasurementRejected or Activity.Blocked or Activity.Cancelled))
            {
                CurvedBand(80f, mouthCenter, 22f, 2.8f, 3.3f, 0f, tint);
                return;
            }
            if (!preview && RenderedActivity == Activity.AwaitingConfirmation)
            {
                RoundedRect(80f, mouthCenter, 10f, 7f, 3.5f, tint);
                return;
            }
            if (state is SparkState.Thinking or SparkState.Waiting)
            {
                int active = Mathf.FloorToInt(now * 3f) % 3;
                for (int i = 0; i < 3; i++)
                {
                    float size = active == i ? 4.5f : 3.2f;
                    RoundedRect(72f + i * 8f, mouthCenter, size, size, size * .5f, tint);
                }
                return;
            }
            if (!preview && RenderedActivity == Activity.Measuring)
            {
                RoundedRect(80f, mouthCenter, 25f, 2.7f, 1.3f, tint);
                float marker = Mathf.Sin(now * 4.4f) * 9f;
                RoundedRect(80f + marker, mouthCenter, 3.5f, 7f, 1.6f, tint);
                return;
            }
            if (state is SparkState.Warning or SparkState.Diagnosing or SparkState.Examining or SparkState.Observing)
            {
                CurvedBand(80f, mouthCenter, state == SparkState.Warning ? 15f : 20f, 1.6f, 3.2f, 0f, tint);
                return;
            }

            // A relaxed crescent with rounded corners and a slightly wider success expression.
            float smileWidth = state == SparkState.Success ? 23f : 21.5f;
            float smileDepth = state == SparkState.Success ? 17f : 14.5f;
            float smileX = 80f + gazeX * .24f;
            for (int y = 9; y <= 30; y++)
            for (int x = 54; x <= 106; x++)
            {
                float u = (x + .5f - smileX) / smileWidth;
                float edge = 1f - u * u;
                if (edge <= 0f) continue;
                float lip = 27.5f - 5f * edge + u * gazeX * .08f;
                float lower = lip - (smileDepth - 5f) * Mathf.Sqrt(edge);
                float roundEnd = Mathf.Clamp01((1f - Mathf.Abs(u)) * smileWidth * .8f);
                float alpha = Mathf.Clamp01(Mathf.Min(y + .5f - lower, lip - y - .5f) + .5f);
                Paint(x, y, tint, alpha * roundEnd);
            }
        }

        private void DrawActivityIndicator()
        {
            if (!showActionIndicator || preview || RenderedState == SparkState.Warning) return;
            int count = RenderedActivity switch
            {
                Activity.Working => 1, Activity.Gripping => 2, Activity.Connecting => 4,
                Activity.Recovering => 5, Activity.Measuring => 3,
                Activity.MeasurementRejected or Activity.Blocked or Activity.Cancelled => 2,
                _ => 0,
            };
            Color32 tint = RenderedActivity is Activity.MeasurementRejected or Activity.Blocked or Activity.Cancelled ? Amber : Cyan;
            for (int i = 0; i < count; i++)
                RoundedRect(80f + (i - (count - 1) * .5f) * 5f, 9f, 3f, 2.2f, 1f, tint);
        }

        private void RoundedRect(float x, float y, float width, float height, float radius, Color32 tint)
        {
            float halfW = width * .5f, halfH = height * .5f;
            for (int py = Mathf.Max(0, Mathf.FloorToInt(y - halfH - 1f)); py < Mathf.Min(H, y + halfH + 1f); py++)
            for (int px = Mathf.Max(0, Mathf.FloorToInt(x - halfW - 1f)); px < Mathf.Min(W, x + halfW + 1f); px++)
            {
                float dx = Mathf.Abs(px + .5f - x) - halfW + radius;
                float dy = Mathf.Abs(py + .5f - y) - halfH + radius;
                float outsideX = Mathf.Max(0f, dx), outsideY = Mathf.Max(0f, dy);
                float distance = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                Paint(px, py, tint, Mathf.Clamp01(.55f - distance));
            }
        }

        private void CurvedBand(float x, float y, float width, float height, float thickness, float tilt, Color32 tint)
        {
            float half = width * .5f;
            for (int px = Mathf.Max(0, (int)(x - half - 1f)); px < Mathf.Min(W, x + half + 1f); px++)
            {
                float t = (px + .5f - x) / half;
                float cap = Mathf.SmoothStep(0f, 1f, (1f - Mathf.Abs(t)) * half / 2.6f);
                float center = y + height * (1f - t * t) + tilt * t;
                for (int py = Mathf.Max(0, (int)(center - thickness)); py < Mathf.Min(H, center + thickness); py++)
                    Paint(px, py, tint, Mathf.Clamp01(thickness * .5f + .5f - Mathf.Abs(py + .5f - center)) * cap);
            }
        }

        private void Paint(int x, int y, Color32 tint, float coverage)
        {
            int index = y * W + x;
            byte alpha = (byte)Mathf.RoundToInt(coverage * 255f);
            if (alpha <= pixels[index].a) return;
            tint.a = alpha;
            pixels[index] = tint;
        }
    }
}
