using System;
using Battle;
using Battle.Attacks;
using HarmonyLib;
using PeglinBalatroScore.Core;
using PeglinUtils.Locators;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PeglinBalatroScore
{
    /// <summary>
    /// The Balatro-style "pegs x damage" score that sits on top of the enemy scroll in battle. Resets to 0 x 0 when a
    /// shot is fired, counts up as pegs are hit, then shows the game's real total for a few seconds.
    /// </summary>
    internal class ScoreHud : MonoBehaviour
    {
        private const float BoxHeight = 58f;

        /// <summary>Height of the CRIT / MULTIBALL / HEAL line under the score.</summary>
        private const float LabelHeight = 28f;

        /// <summary>The labels' font size (the box numbers go up to 46, the "x" is 40).</summary>
        private const float LabelFontSize = 44f;

        /// <summary>Space between the bottom of the boxes and the label line.</summary>
        private const float LabelGap = 4f;

        /// <summary>Space for the "x" between the two boxes.</summary>
        private const float TimesGap = 48f;

        /// <summary>Like the numbers, the "x" sits high in its line and is nudged down to line up with them.</summary>
        private const float TimesDrop = -6f;

        // Where the widget lives, as fractions of the game's 16:9 view (Peglin letterboxes to 16:9 at any resolution).
        // It fills the gap right of the pegboard's brick wall, centred between the bottom of the forest strip and the
        // top of the enemy scroll.
        private const float ForestBottom = 0.312f;
        private const float ScrollTop = 0.413f;
        private const float WallRight = 0.8075f;
        private const float SideMargin = 0.01f;

        /// <summary>Space between the bottom of the score and a boss health bar pushed below it, as a share of screen height.</summary>
        private const float BossBarGap = 0.012f;

        private const float ShiftSpeed = 10f;

        /// <summary>How much of the gap between the forest and the scroll the boxes take up.</summary>
        private const float BandFill = 0.56f;

        private const float BurstSeconds = 0.8f;
        private const float BurstExtraIntensity = 0.9f;
        private const float IntensityRiseSpeed = 3f;
        private const float IntensityFallSpeed = 1.2f;
        private const float FadeSpeed = 6f;

        /// <summary>How long the total takes to fade out when its time is up, in real seconds.</summary>
        private const float ResultFadeSeconds = 0.3f;

        /// <summary>Shake strength at its strongest (1 is the shake at the boss's HP).</summary>
        private const float MaxShake = 1.6f;

        private static ScoreHud _instance;

        private readonly ScoreTracker _tracker = new ScoreTracker();

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private ScoreTooltip _tooltip;
        private TooltipManager _gameTooltips;
        private GameObject _bossBars;
        private readonly System.Collections.Generic.List<ScreenShift> _shifts = new System.Collections.Generic.List<ScreenShift>();
        private float _nextShiftSearch;
        private float _shift;
        private bool _loggedShift;
        private string _loggedFlameNote;
        private float _resultFade;
        private readonly System.Collections.Generic.List<Canvas> _tooltipCanvases = new System.Collections.Generic.List<Canvas>();
        private float _nextTooltipSearch;
        private bool _loggedSorting;
        private double _flameStart = FlameCurve.StartRatio;
        private RectTransform _root;
        private ScoreBox _pegs;
        private ScoreBox _damage;
        private ScoreBox _result;
        private TextMeshProUGUI _times;
        private OverkillStamp _overkill;

        private BattleController _battle;
        // Set when the game ends a battle (it opens the reward or death screen on that same call). It stays set after
        // the battle scene is gone, and clears as soon as a different battle is found: every battle has its own
        // BattleController, so this doesn't depend on any start event.
        private BattleController _endedBattle;
        private bool _battleEnded;
        private Act4WinCreditsController _credits;
        private float _nextCreditsSearch;
        private EnemyInfoManager _scroll;
        private float _nextScrollSearch;
        private bool _fontApplied;
        private float _nextFontSearch;
        private bool _warnedRead;
        private float _layoutWidth = -1f;
        private RectTransform _timesRect;

        // NEW BEST, the shot labels and the count-up.
        private NewBestStamp _newBest;
        private RectTransform _labelsRect;
        private TextMeshProUGUI _labels;
        private TextMeshProUGUI _labelsShadow;
        private string _labelText = string.Empty;
        private int _shotNumber;
        private int _balls;
        private bool _crit;
        private bool _isNewBest;
        private long _offeredTotal = -1;
        private float _resultAge;
        private bool _arrived;

        private ShotDamage _lastRead;
        private bool _hasRead;
        private long _target;
        private long _previousTotal;
        private double _intensity;
        private float _burst;
        private float _alpha;
        private ScorePhase _shownPhase = ScorePhase.Ready;
        private bool _shownHeal;

        public static void Ensure()
        {
            if (_instance != null)
            {
                return;
            }
            // Hidden and unsaved like PeglinQuickRestart's host: a plain object made at load time doesn't survive here.
            GameObject host = new GameObject("PeglinBalatroScore") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<ScoreHud>();
            host.AddComponent<BombChestHud>();
        }

        internal static ScoreHud Instance => _instance;

        /// <summary>Thrown bombs' damage this turn, reported to other mods when the next shot is fired or the battle ends.</summary>
        internal static readonly BombTally Bombs = new BombTally();

        /// <summary>The target chosen for the latest shot; 0 before the first one.</summary>
        internal long CurrentTarget => _target;

        /// <summary>The target of the latest damaging shot (bombs are measured against it, even after a healing shot).</summary>
        private long _damageTarget;

        /// <summary>The canvas the score draws on; the bomb chest shares it so both sit under the game's tooltips.</summary>
        internal RectTransform CanvasRect => _canvasRect;

        internal Canvas HudCanvas => _canvas;

        /// <summary>The camera that draws the canvas, or null while it's still an overlay.</summary>
        internal Camera HudCamera => CanvasCamera;

        /// <summary>Put the canvas on the game camera now (the score only does this while it's visible).</summary>
        internal void SyncCanvasNow()
        {
            SyncCanvas();
        }

        /// <summary>The game spawned another ball during the shot (a multiball peg, a relic's extra ball).</summary>
        internal static void ExtraBall()
        {
            if (_instance != null && _instance._tracker.Phase == ScorePhase.Counting)
            {
                _instance._balls++;
            }
        }

        /// <summary>The attack went out: use its exact total (a few relics only apply their multiplier now).</summary>
        internal static void AttackFired(AttackManager attackManager, int pegTally, float damageMultiplier, long damageBonus, int critCount)
        {
            if (_instance == null
                || (_instance._tracker.Phase != ScorePhase.Result && !_instance._tracker.ReportPending))
            {
                return;
            }
            long total = attackManager.GetCurrentDamage(pegTally, damageMultiplier, damageBonus, critCount);
            _instance._tracker.RefineResult(total);
            _instance.Report();
        }

        private void Awake()
        {
            GameObject canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            // Overlay until a game camera is found; then SyncCanvas puts it on that camera so tooltips can draw over it.
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = (RectTransform)canvasObject.transform;

            _root = ScoreBox.NewRect("Score", canvasObject.transform);
            _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0.5f, 0.5f);

            // Flames go first so they draw behind every box.
            RectTransform flames = ScoreBox.NewRect("Flames", _root);
            _pegs = new ScoreBox(_root, flames, "Pegs", TextAlignmentOptions.Right, 11, ScoreColours.PegsFlame);
            _damage = new ScoreBox(_root, flames, "Damage", TextAlignmentOptions.Left, 23, ScoreColours.DamageFlame);
            _pegs.SetColours(ScoreColours.PegsFace, ScoreColours.PegsShade);
            _damage.SetColours(ScoreColours.DamageFace, ScoreColours.DamageShade);

            _timesRect = ScoreBox.NewRect("Times", _root);
            _times = _timesRect.gameObject.AddComponent<TextMeshProUGUI>();
            _times.text = "x";
            _times.fontSize = 40f;
            // Centre on the glyph's drawn shape, not its advance width, so the gaps either side of the "x" match.
            _times.alignment = TextAlignmentOptions.CenterGeoAligned;
            _times.color = ScoreColours.Times;
            _times.raycastTarget = false;

            _result = new ScoreBox(_root, flames, "Result", TextAlignmentOptions.Center, 37, null);
            _result.SetColours(ScoreColours.ResultFace, ScoreColours.ResultShade);
            _result.AddBorder(ScoreColours.ResultBorder);

            _overkill = new OverkillStamp(_root);
            _newBest = new NewBestStamp(_root);

            _labelsRect = ScoreBox.NewRect("Labels", _root);
            _labelsShadow = NewLabelText("Shadow", ScoreColours.Outline);
            _labelsShadow.rectTransform.anchoredPosition = new Vector2(2f, -2f);
            _labels = NewLabelText("Text", ScoreColours.DamageFace);
            _labelsRect.gameObject.SetActive(false);
            _tooltip = new ScoreTooltip(canvasObject.transform);

            LayoutWidget(312f);
            ShowValues(0, 0);
            ApplyPhaseLayout();
            _root.gameObject.SetActive(false);
        }

        private TextMeshProUGUI NewLabelText(string name, Color colour)
        {
            RectTransform rect = ScoreBox.NewRect(name, _labelsRect);
            ScoreBox.Stretch(rect);
            // A fixed size (FitLabels shrinks only a label too wide for the score): auto-sizing fits the font's whole
            // line spacing into the line, which leaves the letters far smaller than the line.
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = false;
            text.fontSize = LabelFontSize;
            text.color = colour;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private void OnEnable()
        {
            PachinkoBall.OnShotFired = (PachinkoBall.PachinkoBallFired)Delegate.Combine(PachinkoBall.OnShotFired, new PachinkoBall.PachinkoBallFired(OnShotFired));
            BattleController.OnShotComplete = (BattleController.ShotComplete)Delegate.Combine(BattleController.OnShotComplete, new BattleController.ShotComplete(OnShotComplete));
            BattleController.OnBattleEnded = (BattleController.BattleEvent)Delegate.Combine(BattleController.OnBattleEnded, new BattleController.BattleEvent(OnBattleEnded));
            BattleController.OnBattleStarted = (BattleController.BattleEvent)Delegate.Combine(BattleController.OnBattleStarted, new BattleController.BattleEvent(OnBattleStarted));
        }

        private void OnDisable()
        {
            PachinkoBall.OnShotFired = (PachinkoBall.PachinkoBallFired)Delegate.Remove(PachinkoBall.OnShotFired, new PachinkoBall.PachinkoBallFired(OnShotFired));
            BattleController.OnShotComplete = (BattleController.ShotComplete)Delegate.Remove(BattleController.OnShotComplete, new BattleController.ShotComplete(OnShotComplete));
            BattleController.OnBattleEnded = (BattleController.BattleEvent)Delegate.Remove(BattleController.OnBattleEnded, new BattleController.BattleEvent(OnBattleEnded));
            BattleController.OnBattleStarted = (BattleController.BattleEvent)Delegate.Remove(BattleController.OnBattleStarted, new BattleController.BattleEvent(OnBattleStarted));
        }

        private void OnBattleStarted()
        {
            // Bombs left over from a battle that never ended cleanly don't belong to this one.
            Bombs.Clear();
            // A total still on show (or fading) when the last battle ended was put away then; don't bring it back here.
            _tracker.Clear();
            _resultFade = 0f;
            _shownPhase = ScorePhase.Ready;
            _shownHeal = false;
            ApplyPhaseLayout();
            _overkill.Hide();
            _newBest.Hide();
            _labelText = string.Empty;
            // Loading the boss prefab can take a moment the first time in an act; do it now rather than mid-shot.
            BossTarget.Get();
        }

        private void OnDestroy()
        {
            ModLog.Info("Score widget destroyed; it will be rebuilt when the next battle starts.");
            _pegs?.Destroy();
            _damage?.Destroy();
            _result?.Destroy();
            _overkill?.Destroy();
        }

        private void OnShotFired(Vector2 aimVector)
        {
            // Before this shot starts: the last shot, if its attack never refined it, then last turn's bombs, which have
            // all landed by the time Peglin fires again.
            Report();
            ReportBombs();
            BattleController battle = FindBattle();
            // Extra balls from the same shot (summoning circle, multiball) also report a fire: keep counting.
            if (battle == null || !BattleController.BattleActive || _tracker.Phase == ScorePhase.Counting
                || BattleController.CurrentBattleState == BattleController.BattleState.NAVIGATION)
            {
                if (_tracker.Phase == ScorePhase.Counting)
                {
                    _balls++;
                }
                return;
            }
            bool isHeal = battle.attackManager != null && battle.attackManager.isHeal;
            _tracker.ResultHoldSeconds = Plugin.ResultSeconds.Value;
            _tracker.BeginShot(isHeal);
            _shotNumber++;
            _balls = 1;
            _crit = false;
            _isNewBest = false;
            _offeredTotal = -1;
            _newBest.Hide();
            // Providers are asked first and the map's boss is only used when none of them has an opinion, so a cached
            // map target can never hide a provider's value.
            long provided = isHeal ? 0 : BalatroScoreApi.Providers.Resolve();
            _target = ShotTargetRules.Choose(isHeal, isHeal ? PlayerMaxHealth(battle) : 0, provided,
                provided > 0 || isHeal ? 0 : BossTarget.Get(), BattleController.IsBossBattle,
                () => ToughestEnemyOnScreen(bossOnly: true), () => ToughestEnemyOnScreen(bossOnly: false));
            if (!isHeal)
            {
                _damageTarget = _target;
            }
            int floor = BossTarget.FloorInAct();
            _flameStart = FlameCurve.StartRatioForFloor(floor);
            string flameNote = $"floor {floor}: flames light at {_flameStart:P0} of {_target} = {Math.Ceiling(_flameStart * _target)} {(isHeal ? "healing" : "damage")}";
            if (flameNote != _loggedFlameNote)
            {
                _loggedFlameNote = flameNote;
                ModLog.Info($"Score target for this battle, {flameNote}.");
            }
            _previousTotal = 0;
            _hasRead = false;
            _overkill.Hide();
        }

        private void OnShotComplete()
        {
            if (_tracker.Phase != ScorePhase.Counting)
            {
                return;
            }
            ReadGame(force: true);
            _tracker.CompleteShot(_tracker.Total);
        }

        private void OnBattleEnded()
        {
            // The game can end the battle the moment the last ball stops, before telling us the shot is complete (every
            // enemy died during the shot): finish it here so it shows and is reported like any other.
            if (_tracker.Phase == ScorePhase.Counting)
            {
                ReadGame(force: true);
                _tracker.CompleteShot(_tracker.Total);
            }
            Report();
            ReportBombs();
            _endedBattle = FindBattle();
            _battleEnded = true;
        }

        private void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            float time = Time.unscaledTime;
            BattleController battle = FindBattle();

            if (_tracker.Phase == ScorePhase.Counting)
            {
                if (battle == null)
                {
                    _tracker.Clear();
                }
                else if (BattleController.CurrentBattleState == BattleController.BattleState.AWAITING_SHOT)
                {
                    // The shot-complete event was missed somehow; show what we have rather than getting stuck.
                    _tracker.CompleteShot(_tracker.Total);
                }
                else
                {
                    ReadGame(force: false);
                }
            }
            if (_battleEnded && battle != null && !ReferenceEquals(battle, _endedBattle))
            {
                _battleEnded = false;
                _endedBattle = null;
            }
            // Paused mid-battle: the score stays up, and a total on show doesn't run out while the menu is open. Once the
            // battle is over it always runs out, so it can't be left standing on a screen that stops time.
            TrackBest();
            _tracker.Tick(Time.timeScale > 0f || _battleEnded ? deltaTime : 0f);

            bool inBattle = battle != null && BattleController.BattleActive
                && BattleController.CurrentBattleState != BattleController.BattleState.NAVIGATION;
            bool endOfRun = EndOfRunShowing(battle);
            bool wanted = HudVisibility.ShouldShow(Plugin.ShowScore.Value,
                BalatroScoreApi.IsSuppressed(BalatroScoreApi.PartScore), endOfRun, _battleEnded, _tracker.Phase,
                inBattle, ScrollVisible());
            // The win cutscene and credits get a clean screen straight away; everything else fades.
            _alpha = endOfRun ? 0f : Mathf.MoveTowards(_alpha, wanted ? 1f : 0f, FadeSpeed * deltaTime);
            if (_alpha <= 0f)
            {
                if (_root.gameObject.activeSelf)
                {
                    _root.gameObject.SetActive(false);
                }
                _tooltip.Hide();
                return;
            }
            _root.gameObject.SetActive(true);
            ApplyFont();
            SyncCanvas();
            Place();
            Animate(deltaTime, time);
            UpdateTooltip();
        }

        /// <summary>Tells other mods about the finished shot, once, with its final total.</summary>
        private void Report()
        {
            if (_tracker.TakeReport(out long total, out bool heal))
            {
                if (!heal)
                {
                    // The final total, which can come after the result is gone: the best follows it.
                    OfferBest(total);
                }
                BalatroScoreApi.ReportShot(heal, total, _target);
            }
        }

        /// <summary>Tells other mods the thrown bombs' total since the last report, if any bomb did damage.</summary>
        private void ReportBombs()
        {
            if (Bombs.TakeTotal(out long total))
            {
                BalatroScoreApi.ReportBombs(total, _damageTarget);
            }
        }

        /// <summary>While the mouse is over the score, explain it and show the last shot.</summary>
        private void UpdateTooltip()
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(_root, Input.mousePosition, CanvasCamera))
            {
                _tooltip.Hide();
                return;
            }
            string text = ScoreExplanation.Build(_tracker.LastShotTotal, _tracker.LastShotWasHeal, BestShotStore.RunBest);

            Vector3[] corners = new Vector3[4];
            _root.GetWorldCorners(corners);
            Vector2 bottomRight = _canvasRect.InverseTransformPoint(corners[3]);
            _tooltip.Show(text, bottomRight, -_canvasRect.rect.height / 2f);
        }

        private void ReadGame(bool force)
        {
            BattleController battle = FindBattle();
            if (battle == null)
            {
                return;
            }
            try
            {
                ShotDamage read = ShotDamage.ReadInputs(battle);
                if (!force && _hasRead && read.SameInputs(_lastRead))
                {
                    return;
                }
                read.Calculate(battle);
                _lastRead = read;
                _hasRead = true;
                _tracker.Update(read.PegTally, read.PerPeg, read.Total);
                if (read.CritCount > 0)
                {
                    _crit = true;
                }
            }
            catch (Exception e)
            {
                if (!_warnedRead)
                {
                    _warnedRead = true;
                    Plugin.Log.LogWarning($"Couldn't read the shot's damage from the game: {e}");
                }
            }
        }

        private void Animate(float deltaTime, float time)
        {
            if (_tracker.Phase != _shownPhase || _tracker.IsHeal != _shownHeal)
            {
                bool toResult = _tracker.Phase == ScorePhase.Result;
                // When the result times out, fade it away over the 0 x 0 boxes. A new shot cuts it off at once.
                bool timedOut = _shownPhase == ScorePhase.Result && _tracker.Phase == ScorePhase.Ready;
                _resultFade = timedOut ? ResultFadeSeconds : 0f;
                _shownPhase = _tracker.Phase;
                _shownHeal = _tracker.IsHeal;
                ApplyPhaseLayout();
                if (toResult)
                {
                    _result.SetValue(-1, string.Empty);
                    _resultAge = 0f;
                    _arrived = false;
                }
            }

            long total = _tracker.Total;
            if (_tracker.Phase == ScorePhase.Result)
            {
                _resultAge += deltaTime;
                // The total rolls up to its value, Balatro style; the stamps wait for it to arrive.
                long shown = _arrived || !Plugin.CountUp.Value ? total : CountUp.Value(total, _resultAge);
                if (!_arrived)
                {
                    _result.SetValue(shown, ScoreFormat.Format(shown), punch: false);
                    _arrived = shown >= total;
                    if (_arrived)
                    {
                        _result.Punch(1f);
                    }
                }
                else
                {
                    // A correction as the attack goes out still lands with a jolt if it grows.
                    _result.SetValue(total, ScoreFormat.Format(total));
                }
                bool overkillWanted = Plugin.ShowOverkill.Value && !BalatroScoreApi.IsSuppressed(BalatroScoreApi.PartOverkill);
                if (!overkillWanted)
                {
                    _overkill.Hide();
                }
                else if (_arrived && _target > 0 && total >= _target)
                {
                    // Healing past your max HP gets a green OVERHEAL instead.
                    _overkill.Show(_tracker.IsHeal);
                }
                if (!Plugin.ShowNewBest.Value || !_isNewBest || BalatroScoreApi.IsSuppressed(BalatroScoreApi.PartNewBest))
                {
                    _newBest.Hide();
                }
                else if (_arrived)
                {
                    _newBest.Show();
                }
            }
            else
            {
                ShowValues(_tracker.Pegs, _tracker.PerPeg);
                if (_tracker.Phase == ScorePhase.Ready && _resultFade <= 0f)
                {
                    _overkill.Hide();
                    _newBest.Hide();
                }
            }
            UpdateLabels();

            if (_tracker.Phase != ScorePhase.Ready && FlameCurve.CrossedTarget(_previousTotal, total, _target))
            {
                _burst = BurstSeconds;
                _pegs.Punch(1f);
                _damage.Punch(1f);
                _result.Punch(1f);
            }
            _previousTotal = total;
            _burst = Mathf.Max(0f, _burst - deltaTime);

            double wantedIntensity = _tracker.Phase == ScorePhase.Ready ? 0 : FlameCurve.Intensity(total, _target, _flameStart);
            double speed = wantedIntensity > _intensity ? IntensityRiseSpeed : IntensityFallSpeed;
            _intensity = MoveTowards(_intensity, wantedIntensity, speed * deltaTime);
            double flames = Plugin.ShowFlames.Value ? _intensity + BurstExtraIntensity * (_burst / BurstSeconds) : 0;
            // The flames have no ceiling, but the shake does, so huge totals stay readable.
            float shake = Plugin.ShakeNumbers.Value ? Mathf.Min(MaxShake, (float)_intensity + _burst) : 0f;

            _pegs.Tick(deltaTime, time, shake, flames);
            _damage.Tick(deltaTime, time, shake, flames);
            _result.Tick(deltaTime, time, shake, 0);
            _overkill.Tick(deltaTime, time);
            _newBest.Tick(deltaTime, time);
            FadeResult(deltaTime);
        }

        /// <summary>Whether the CRIT/MULTIBALL/HEAL row shows: on in the config and not hidden by another mod.</summary>
        private static bool LabelsWanted => Plugin.ShowShotLabels.Value && !BalatroScoreApi.IsSuppressed(BalatroScoreApi.PartLabels);

        /// <summary>CRIT, MULTIBALL, HEAL under the score while a shot is in play or its total is on show.</summary>
        private void UpdateLabels()
        {
            if (_tracker.Phase != ScorePhase.Ready)
            {
                _labelText = LabelsWanted
                    ? ShotLabels.Build(_crit, _balls, _tracker.IsHeal) : string.Empty;
            }
            else if (_resultFade <= 0f)
            {
                // Kept while the result fades out, then cleared.
                _labelText = string.Empty;
            }
            if (_labels.text != _labelText)
            {
                _labels.text = _labelText;
                _labelsShadow.text = _labelText;
                FitLabels();
            }
            if (_resultFade <= 0f)
            {
                SetLabelsAlpha(1f);
            }
            bool on = _labelText.Length > 0;
            if (_labelsRect.gameObject.activeSelf != on)
            {
                _labelsRect.gameObject.SetActive(on);
            }
            _labels.color = _tracker.IsHeal || (_tracker.Phase == ScorePhase.Ready && _shownHeal)
                ? (Color)ScoreColours.HealFlame.Bright : (Color)ScoreColours.DamageFace;
        }

        /// <summary>Full size, unless the label is wider than the score; then just small enough to fit.</summary>
        private void FitLabels()
        {
            float size = LabelFontSize;
            if (_labelText.Length > 0)
            {
                _labels.fontSize = LabelFontSize;
                float wanted = _labels.GetPreferredValues(_labelText, float.PositiveInfinity, float.PositiveInfinity).x;
                float room = _labelsRect.rect.width;
                if (wanted > room && room > 0f)
                {
                    size = Mathf.Max(10f, LabelFontSize * room / wanted);
                }
            }
            _labels.fontSize = size;
            _labelsShadow.fontSize = size;
        }

        private void SetLabelsAlpha(float alpha)
        {
            _labels.alpha = alpha;
            _labelsShadow.alpha = alpha;
        }

        /// <summary>
        /// Offer a damaging shot's total to the run's best. Runs whether or not the score is on screen, so the best is
        /// kept even with the score hidden.
        /// </summary>
        private void TrackBest()
        {
            if (_tracker.Phase == ScorePhase.Result && !_tracker.IsHeal)
            {
                OfferBest(_tracker.Total);
            }
        }

        private void OfferBest(long total)
        {
            if (total == _offeredTotal)
            {
                return;
            }
            _offeredTotal = total;
            _isNewBest = BestShotStore.Offer(_shotNumber, total);
        }

        private void ShowValues(long pegs, long perPeg)
        {
            _pegs.SetValue(pegs, ScoreFormat.Format(pegs));
            _damage.SetValue(perPeg, ScoreFormat.Format(perPeg));
        }

        /// <summary>The boxes are replaced by the single result box while the total is on show.</summary>
        private void ApplyPhaseLayout()
        {
            bool result = _tracker.Phase == ScorePhase.Result;
            _pegs.SetVisible(1f);
            _damage.SetVisible(1f);
            _pegs.Rect.gameObject.SetActive(!result);
            _damage.Rect.gameObject.SetActive(!result);
            _times.gameObject.SetActive(!result);
            // A fading result stays up, on top of the boxes, until FadeResult finishes it.
            _result.SetVisible(result || _resultFade > 0f ? 1f : 0f);
            _result.Rect.gameObject.SetActive(result || _resultFade > 0f);

            bool heal = _tracker.IsHeal;
            _damage.SetColours(heal ? ScoreColours.HealFace : ScoreColours.DamageFace,
                heal ? ScoreColours.HealShade : ScoreColours.DamageShade,
                heal ? ScoreColours.HealFlame : ScoreColours.DamageFlame);
            if (result)
            {
                // Only on the way in: a healing total keeps its colour while it fades out.
                _result.SetTextColour(heal ? ScoreColours.HealFlame.Bright : ScoreColours.Text);
            }
        }

        /// <summary>Fade the timed-out result (and its stamp) away, then put it away.</summary>
        private void FadeResult(float deltaTime)
        {
            if (_resultFade <= 0f)
            {
                return;
            }
            _resultFade = Mathf.Max(0f, _resultFade - deltaTime);
            float alpha = _resultFade / ResultFadeSeconds;
            _result.SetVisible(alpha);
            _overkill.SetAlpha(alpha);
            _newBest.SetAlpha(alpha);
            SetLabelsAlpha(alpha);
            if (_resultFade <= 0f)
            {
                _result.Rect.gameObject.SetActive(false);
                _overkill.Hide();
                _newBest.Hide();
                SetLabelsAlpha(1f);
            }
        }

        /// <summary>
        /// Fill the gap right of the pegboard wall, centred between the forest strip and the enemy scroll. Worked out
        /// from the game's letterboxed 16:9 view, so it lands in the same place at any resolution.
        /// </summary>
        private void Place()
        {
            Camera camera = Camera.main;
            Rect view = camera != null ? camera.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
            float left = view.x + view.width * (WallRight + SideMargin);
            float right = view.xMax - view.width * SideMargin;
            float top = view.yMax - view.height * ForestBottom;
            float bottom = view.yMax - view.height * ScrollTop;

            Vector2 topLeft = ToCanvas(new Vector2(left, top));
            Vector2 bottomRight = ToCanvas(new Vector2(right, bottom));
            float bandHeight = topLeft.y - bottomRight.y;
            float scale = Mathf.Max(0.1f, bandHeight * BandFill / BoxHeight * Plugin.Scale.Value);
            float width = (bottomRight.x - topLeft.x) / scale;
            if (Mathf.Abs(width - _layoutWidth) > 0.5f)
            {
                LayoutWidget(width);
            }

            // With labels on, centre the boxes and the label line together, so the labels clear the enemy scroll.
            float lift = LabelsWanted ? (LabelGap + LabelHeight) / 2f * scale : 0f;
            _root.anchoredPosition = (topLeft + bottomRight) / 2f + new Vector2(Plugin.OffsetX.Value, Plugin.OffsetY.Value + lift);
            _root.localScale = Vector3.one * scale;
        }

        private Vector2 ToCanvas(Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPoint, CanvasCamera, out Vector2 local);
            return local;
        }

        private void FindTooltipCanvases()
        {
            _tooltipCanvases.Clear();
            _gameTooltips = FindObjectOfType<TooltipManager>();
            if (_gameTooltips != null && _gameTooltips.GetComponent<Canvas>() != null)
            {
                _tooltipCanvases.Add(_gameTooltips.GetComponent<Canvas>());
            }
            // Relic tooltips sit hidden on the relic bar until hovered, so look through inactive ones too.
            foreach (RelicTooltip relicTooltip in Resources.FindObjectsOfTypeAll<RelicTooltip>())
            {
                if (!relicTooltip.gameObject.scene.IsValid())
                {
                    continue;
                }
                Canvas canvas = relicTooltip.GetComponentInParent<Canvas>(true);
                if (canvas != null && !_tooltipCanvases.Contains(canvas.rootCanvas))
                {
                    _tooltipCanvases.Add(canvas.rootCanvas);
                }
            }
        }

        private Camera CanvasCamera => _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;

        /// <summary>
        /// Draw on the game camera just above the enemy scroll and below the game's tooltips. An overlay canvas would
        /// always cover tooltips, since overlays draw after every camera.
        /// </summary>
        private void SyncCanvas()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                return;
            }
            EnemyInfoManager scroll = FindScroll();
            Canvas reference = scroll != null && scroll.GetComponentInParent<Canvas>() != null ? scroll.GetComponentInParent<Canvas>().rootCanvas : null;
            if (Time.unscaledTime >= _nextTooltipSearch)
            {
                _nextTooltipSearch = Time.unscaledTime + 2f;
                FindTooltipCanvases();
            }
            Canvas tooltips = _gameTooltips != null ? _gameTooltips.GetComponent<Canvas>() : null;

            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = camera;
            int layer = reference != null ? reference.sortingLayerID : (tooltips != null ? tooltips.sortingLayerID : 0);
            int order = reference != null ? reference.sortingOrder + 1 : (tooltips != null ? tooltips.sortingOrder - 1 : 0);
            // Stay under every canvas that shows tooltips (the general tooltips and the relic bar's relic tooltips).
            foreach (Canvas tooltipCanvas in _tooltipCanvases)
            {
                if (tooltipCanvas != null && tooltipCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    && tooltipCanvas.sortingLayerID == layer && order >= tooltipCanvas.sortingOrder)
                {
                    order = tooltipCanvas.sortingOrder - 1;
                }
            }
            _canvas.sortingLayerID = layer;
            _canvas.sortingOrder = order;
            // Anywhere between the camera's clip planes works for an orthographic camera; match the scroll if it can.
            float distance = reference != null && reference.renderMode == RenderMode.ScreenSpaceCamera ? reference.planeDistance : 10f;
            _canvas.planeDistance = Mathf.Clamp(distance, camera.nearClipPlane + 0.01f, camera.farClipPlane - 0.01f);

            if (!_loggedSorting)
            {
                _loggedSorting = true;
                ModLog.Info($"Score drawn on camera {camera.name}, sorting layer {SortingLayer.IDToName(layer)} order {order} " +
                    $"(scroll {(reference != null ? reference.sortingOrder.ToString() : "?")}, tooltip canvases " +
                    $"{string.Join(", ", _tooltipCanvases.ConvertAll(c => c == null ? "?" : $"{c.name} {c.renderMode} {SortingLayer.IDToName(c.sortingLayerID)}/{c.sortingOrder}"))}).");
            }
        }

        /// <summary>Two boxes and the "x" across the given width; the result box and stamp span all of it.</summary>
        private void LayoutWidget(float width)
        {
            _layoutWidth = width;
            _root.sizeDelta = new Vector2(width, BoxHeight);
            float boxWidth = Mathf.Max(40f, (width - TimesGap) / 2f);
            float boxX = TimesGap / 2f + boxWidth / 2f;
            _pegs.Layout(new Vector2(-boxX, 0f), new Vector2(boxWidth, BoxHeight));
            _damage.Layout(new Vector2(boxX, 0f), new Vector2(boxWidth, BoxHeight));
            _timesRect.anchoredPosition = new Vector2(0f, TimesDrop);
            _timesRect.sizeDelta = new Vector2(TimesGap, BoxHeight);
            _result.Layout(Vector2.zero, new Vector2(width, BoxHeight));
            // Above the result box, among the flames, rather than over the total.
            _overkill.Layout(new Vector2(0f, BoxHeight / 2f + 30f), new Vector2(width * 0.9f, 44f));
            // A sticker on the result's top-left corner, drawn over the OVERKILL stamp's edge if both show.
            float bestWidth = Mathf.Min(280f, width * 0.75f);
            _newBest.Layout(new Vector2(-width / 2f + bestWidth / 2f - 6f, BoxHeight / 2f + 6f), new Vector2(bestWidth, 60f));
            _labelsRect.anchoredPosition = new Vector2(0f, -BoxHeight / 2f - LabelGap - LabelHeight / 2f);
            _labelsRect.sizeDelta = new Vector2(width, LabelHeight);
        }

        /// <summary>
        /// In boss fights the game puts the boss health bar in the gap the score uses. Push the bar (and the enemy
        /// scroll under it) down just far enough to sit below the score, and put them back when the score is hidden.
        /// Runs after the game's own Update and animations so it has the last word on their positions.
        /// </summary>
        private void LateUpdate()
        {
            float wanted = 0f;
            if (_root.gameObject.activeSelf && BattleController.IsBossBattle && TryBossBarTop(out float barTop))
            {
                Vector3[] corners = new Vector3[4];
                // With labels on, keep their line clear too (always, so the bar doesn't bob as they come and go).
                (LabelsWanted ? _labelsRect : _root).GetWorldCorners(corners);
                float scoreBottom = RectTransformUtility.WorldToScreenPoint(CanvasCamera, corners[0]).y;
                float gap = Screen.height * BossBarGap;
                // barTop is measured where the bar sits now, already pushed down by the current shift.
                wanted = Mathf.Max(0f, barTop + _shift - (scoreBottom - gap));
            }
            _shift = wanted <= 0f && _shift < 0.5f ? 0f : Mathf.Lerp(_shift, wanted, 1f - Mathf.Exp(-ShiftSpeed * Time.unscaledDeltaTime));

            if (Time.unscaledTime >= _nextShiftSearch || _shifts.Exists(s => !s.Alive))
            {
                _nextShiftSearch = Time.unscaledTime + 1f;
                FindShiftTargets();
            }
            foreach (ScreenShift shift in _shifts)
            {
                shift.Apply(_shift);
            }
            if (_shift > 0f && !_loggedShift)
            {
                _loggedShift = true;
                ModLog.Info($"Moved down to make room for the score (target {wanted:0}px): " +
                    string.Join(", ", _shifts.ConvertAll(s => s.Target != null ? s.Target.name : "?")));
            }
        }

        /// <summary>
        /// The boss health bars and every part of the enemy scroll. The scroll's art, mask and list don't all hang
        /// off one object, so each is moved, but only the top-most ones: moving a parent already moves its children.
        /// Existing shifts are kept so an object that's already moved isn't treated as being in its own spot.
        /// </summary>
        private void FindShiftTargets()
        {
            _shifts.RemoveAll(s => !s.Alive);
            System.Collections.Generic.List<Transform> candidates = new System.Collections.Generic.List<Transform>();
            if (_bossBars != null)
            {
                candidates.Add(_bossBars.transform);
            }
            UpcomingEnemyViewLocator upcoming = FindObjectOfType<UpcomingEnemyViewLocator>();
            if (upcoming != null)
            {
                candidates.Add(upcoming.transform);
            }
            EnemyInfoManager scroll = FindScroll();
            if (scroll != null)
            {
                candidates.Add(scroll.transform);
                if (scroll._scrollAnim != null)
                {
                    candidates.Add(scroll._scrollAnim.transform);
                }
                if (scroll._mask != null)
                {
                    candidates.Add(scroll._mask.transform);
                }
            }

            foreach (Transform candidate in candidates)
            {
                bool underAnother = candidates.Exists(other => other != candidate && candidate.IsChildOf(other));
                bool known = _shifts.Exists(s => s.Target == candidate);
                if (!underAnother && !known)
                {
                    // A newly found parent takes over from any child already being moved on its own.
                    foreach (ScreenShift child in _shifts.FindAll(s => s.Target.IsChildOf(candidate)))
                    {
                        child.Restore();
                        _shifts.Remove(child);
                    }
                    _shifts.Add(new ScreenShift(candidate));
                }
            }
        }

        /// <summary>Screen y of the top of whichever boss health bars are showing.</summary>
        private bool TryBossBarTop(out float top)
        {
            top = float.MinValue;
            if (_bossBars == null)
            {
                try
                {
                    _bossBars = GameObject.FindGameObjectWithTag("BossHealthBar");
                }
                catch (UnityException)
                {
                    // The tag doesn't exist in this game version.
                }
                if (_bossBars == null)
                {
                    return false;
                }
                _nextShiftSearch = 0f;
            }
            Vector3[] corners = new Vector3[4];
            foreach (CanvasGroup bar in _bossBars.GetComponentsInChildren<CanvasGroup>(false))
            {
                if (bar.alpha < 0.05f)
                {
                    continue;
                }
                Camera camera = ScreenShift.CameraFor(bar.transform);
                foreach (Graphic graphic in bar.GetComponentsInChildren<Graphic>(false))
                {
                    graphic.rectTransform.GetWorldCorners(corners);
                    top = Mathf.Max(top, RectTransformUtility.WorldToScreenPoint(camera, corners[1]).y);
                }
            }
            return top > float.MinValue;
        }

        // Made on first use, inside a try: if a game update renames the field, only the end-of-run check is lost.
        private static AccessTools.FieldRef<BattleController, PostBattleController> _postBattleRef;
        private static bool _postBattleRefFailed;

        private static PostBattleController PostBattle(BattleController battle)
        {
            if (_postBattleRef == null && !_postBattleRefFailed)
            {
                try
                {
                    _postBattleRef = AccessTools.FieldRefAccess<BattleController, PostBattleController>("_postBattleController");
                }
                catch (Exception e)
                {
                    _postBattleRefFailed = true;
                    Plugin.Log.LogWarning($"Couldn't find the game's post-battle screen; the score may show over the win cutscene. {e.Message}");
                }
            }
            return _postBattleRef?.Invoke(battle);
        }

        /// <summary>
        /// Whether an end-of-run screen is up: the win cutscene, the Core win cutscene, the fake mines win scene, the
        /// go-to-Core question, or the credits. Only looked at once the battle has ended or there's no battle, the only
        /// times those can show.
        /// </summary>
        private bool EndOfRunShowing(BattleController battle)
        {
            if (battle != null && !_battleEnded)
            {
                return false;
            }
            if (battle != null)
            {
                PostBattleController post = PostBattle(battle);
                if (Active(battle.coreWinTimeline) || (post != null
                    && (Active(post.winTimeline) || Active(post.fakeMinesWinScene) || Active(post.coreQuestionCanvas))))
                {
                    return true;
                }
            }
            if (Time.unscaledTime >= _nextCreditsSearch)
            {
                _nextCreditsSearch = Time.unscaledTime + 1f;
                _credits = FindObjectOfType<Act4WinCreditsController>();
            }
            return _credits != null && _credits.isActiveAndEnabled;
        }

        private static bool Active(GameObject gameObject) => gameObject != null && gameObject.activeInHierarchy;

        private bool ScrollVisible()
        {
            EnemyInfoManager scroll = FindScroll();
            return scroll == null || scroll.isActiveAndEnabled;
        }

        private EnemyInfoManager FindScroll()
        {
            if (_scroll == null && Time.unscaledTime >= _nextScrollSearch)
            {
                _nextScrollSearch = Time.unscaledTime + 1f;
                _scroll = FindObjectOfType<EnemyInfoManager>();
            }
            return _scroll;
        }

        private BattleController FindBattle()
        {
            if (_battle == null && BattleController.BattleActive)
            {
                _battle = FindObjectOfType<BattleController>();
            }
            return _battle;
        }

        /// <summary>
        /// Use the game's own pixel font, taken from the scroll's text when it's around. The font can change while the
        /// game is running (PeglinFonts swaps it, including with its F9 hotkey), so this checks again and follows it.
        /// </summary>
        private void ApplyFont()
        {
            TMP_FontAsset font = null;
            EnemyInfoManager scroll = FindScroll();
            TMP_Text scrollText = scroll != null ? scroll.GetComponentInChildren<TMP_Text>(true) : null;
            if (scrollText != null)
            {
                // Whatever the scroll uses is the game's current font, the vanilla one included: PeglinFonts can swap back.
                font = scrollText.font;
            }
            if (font == null && !_fontApplied && Time.unscaledTime >= _nextFontSearch)
            {
                // Before the scroll exists, borrow any font that isn't TextMeshPro's own default. This is a last
                // resort, so only look now and then rather than every frame.
                _nextFontSearch = Time.unscaledTime + 0.5f;
                foreach (TextMeshProUGUI text in FindObjectsOfType<TextMeshProUGUI>())
                {
                    if (text.font != null && text.font != TMP_Settings.defaultFontAsset && !text.transform.IsChildOf(transform))
                    {
                        font = text.font;
                        break;
                    }
                }
            }
            if (font == null || (_fontApplied && font == GameFont))
            {
                return;
            }
            _pegs.SetFont(font);
            _damage.SetFont(font);
            _result.SetFont(font);
            _times.font = font;
            _overkill.SetFont(font);
            _newBest.SetFont(font);
            _labels.font = font;
            _labelsShadow.font = font;
            // A different font is a different width.
            FitLabels();
            _tooltip.SetFont(font);
            GameFont = font;
            _fontApplied = true;
        }

        /// <summary>The game's own pixel font, once the score has found it (the bomb chest uses it too).</summary>
        internal static TMP_FontAsset GameFont { get; private set; }

        /// <summary>
        /// Find and apply the game's font even when the score itself is hidden (with ShowScore off, say), so the bomb
        /// chest and its damage total still draw in PeglinFonts' font.
        /// </summary>
        internal static void ApplyFontNow()
        {
            if (_instance != null)
            {
                _instance.ApplyFont();
            }
        }

        private static long PlayerMaxHealth(BattleController battle)
        {
            PlayerHealthController health = battle.PlayerHealthController;
            return health != null ? (long)Mathf.Ceil(health.MaxHealth) : 0;
        }

        private static long ToughestEnemyOnScreen(bool bossOnly)
        {
            float toughest = 0f;
            foreach (Battle.Enemies.Enemy enemy in FindObjectsOfType<Battle.Enemies.Enemy>())
            {
                // Barricades are shields in front of an enemy, not the enemy to beat.
                // Nor are dead ones still playing their death on screen.
                if (enemy is BarricadeEnemy || enemy.CurrentHealth <= 0f)
                {
                    continue;
                }
                if (!bossOnly || enemy.enemyTypes.HasFlag(Battle.Enemies.Enemy.EnemyType.Boss))
                {
                    toughest = Mathf.Max(toughest, enemy.maxHealth);
                }
            }
            return (long)Mathf.Ceil(toughest);
        }

        private static double MoveTowards(double current, double target, double maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta)
            {
                return target;
            }
            return current + Math.Sign(target - current) * maxDelta;
        }
    }

    /// <summary>Make sure the widget exists for every battle, in case something destroyed it since the last one.</summary>
    [HarmonyPatch(typeof(BattleController), "OnEnable")]
    internal static class BattleEnablePatch
    {
        private static void Postfix()
        {
            ScoreHud.Ensure();
        }
    }

    /// <summary>
    /// Catches the exact numbers the attack goes out with, to correct the result. Read after Attack has run, because it
    /// adds some bonuses itself (Echo orbs, Echo Chamber, attack-only flat bonuses) before storing them; the game
    /// works out its own damage from the same stored values when the attack fires.
    /// </summary>
    [HarmonyPatch(typeof(AttackManager), nameof(AttackManager.Attack))]
    internal static class AttackFiredPatch
    {
        private static void Postfix(AttackManager __instance)
        {
            try
            {
                Traverse data = Traverse.Create(__instance).Field("_currentAttackData");
                if (data.GetValue() == null)
                {
                    return;
                }
                ScoreHud.AttackFired(__instance, data.Field("PegMultipliersTally").GetValue<int>(),
                    data.Field("DmgMult").GetValue<float>(), data.Field("DmgBonus").GetValue<long>(),
                    data.Field("CriticalHitCount").GetValue<int>());
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't read the attack's final damage: {e.Message}");
            }
        }
    }

    /// <summary>
    /// Extra balls the game spawns mid-shot (multiball pegs, squirrel and gold balls, relics that add balls) don't raise
    /// the shot-fired event, so count them where they're made, for the MULTIBALL label.
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraBallPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            System.Reflection.MethodBase spawn = AccessTools.Method(typeof(PachinkoBall), "SpawnMultiball");
            System.Reflection.MethodBase fromLocation = AccessTools.Method(typeof(PachinkoBall), "SpawnMultiballFromLocation");
            if (spawn != null)
            {
                yield return spawn;
            }
            if (fromLocation != null)
            {
                yield return fromLocation;
            }
        }

        private static void Postfix(GameObject __result)
        {
            if (__result != null)
            {
                ScoreHud.ExtraBall();
            }
        }
    }
}
