// AdMob adapter. Lives outside every .asmdef (compiled into Assembly-CSharp) so it can see the
// Google Mobile Ads plugin however that plugin is packaged, and so the rest of the project builds
// without it. Stack IT ▸ Setup Project adds the STACKIT_ADMOB define once the plugin is installed.
#if STACKIT_ADMOB
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using StackIt.Bootstrap;
using StackIt.Client;
using StackIt.Services;
using Debug = UnityEngine.Debug;
using UnityEngine;
#if UNITY_IOS
using Unity.Advertisement.IosSupport;
#endif

namespace StackIt.AdMob
{
    public sealed class AdMobAdsService : IAdsService
    {
        private readonly AdsConfig _config;
        private RewardedAd _rewarded;
        private InterstitialAd _interstitial;
        private BannerView _banner;
        private bool _bannerWanted;
        private bool _rewardedLoading;
        private bool _interstitialLoading;
        private readonly AdLoadRetry _rewardedRetry = new AdLoadRetry();
        private readonly AdLoadRetry _interstitialRetry = new AdLoadRetry();

        public bool IsInitialized { get; private set; }
        public bool RewardedReady => _rewarded != null && _rewarded.CanShowAd();

        public event Action<AdEvent> AdEvent;

        public bool PrivacyOptionsRequired =>
            ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        public AdMobAdsService(AdsConfig config)
        {
            _config = config;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            AdsServiceRegistry.Factory = () => new AdMobAdsService(AdsConfig.Load());
        }

        // A step whose callback never comes must not keep ads off for the whole session: on Android
        // the consent check answered and then nothing else ran, so no ad was ever requested.
        private static readonly TimeSpan ConsentWait = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan SdkWait = TimeSpan.FromSeconds(15);

        private string _consentError;

        /// <summary>Order required by Google and Apple: UMP consent → ATT prompt → SDK init.</summary>
        public async Task InitializeAsync()
        {
            // The queue OnMain hands callbacks to. MobileAds would make it on first use, but consent
            // runs before that, and its callbacks would wait in a queue nothing drains.
            MobileAdsEventExecutor.Initialize();

            var clock = Stopwatch.StartNew();
            bool answered = await Deadline.Within(GatherConsentAsync(), ConsentWait);
            Step("consent", !answered ? "timeout" : _consentError == null ? "ok" : "failed", clock, _consentError);

            await RequestTrackingAuthorizationAsync();
            // On a timeout this still holds what Google saved, from this launch or an earlier one.
            if (!ConsentInformation.CanRequestAds())
            {
                Step("can_request", "no", clock, ConsentInformation.ConsentStatus.ToString());
                return;
            }
            Step("can_request", "yes", clock);

            var done = new TaskCompletionSource<bool>();
            clock.Restart();
            MobileAds.Initialize(_ => OnMain(() => done.TrySetResult(true)));
            // Ads may load before the SDK reports it has started: go on either way.
            bool started = await Deadline.Within(done.Task, SdkWait);
            Step("sdk", started ? "ok" : "timeout", clock);

            IsInitialized = true;
            LoadRewarded();
            LoadInterstitial();
            if (_bannerWanted) ShowBanner();
        }

        private Task GatherConsentAsync()
        {
            var done = new TaskCompletionSource<bool>();
            var request = new ConsentRequestParameters();
            if (_config.debugForceEeaConsent)
            {
                request.ConsentDebugSettings = new ConsentDebugSettings { DebugGeography = DebugGeography.EEA };
            }
            ConsentInformation.Update(request, updateError => OnMain(() =>
            {
                if (updateError != null)
                {
                    _consentError = "update: " + updateError.Message;
                    done.TrySetResult(false);
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnMain(() =>
                {
                    if (formError != null) _consentError = "form: " + formError.Message;
                    done.TrySetResult(true);
                }));
            }));
            return done.Task;
        }

        /// <summary>One startup step, in logcat and in telemetry (ad_init), so a stall shows where.</summary>
        private void Step(string step, string result, Stopwatch clock, string message = null)
        {
            if (message != null && message.Length > 200) message = message.Substring(0, 200);
            Debug.Log($"Ads startup: {step} {result} after {clock.ElapsedMilliseconds} ms{(message == null ? "" : ": " + message)}");
            AdEvent?.Invoke(new AdEvent(TelemetryEvents.AdInit, null, latencyMs: clock.ElapsedMilliseconds,
                step: step, result: result, message: message));
        }

        private static async Task RequestTrackingAuthorizationAsync()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (ATTrackingStatusBinding.GetAuthorizationTrackingStatus() !=
                ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED) return;
            ATTrackingStatusBinding.RequestAuthorizationTracking();
            // The binding has no completion callback: wait until the user answers (max ~60 s).
            for (int i = 0; i < 600; i++)
            {
                await Task.Delay(100);
                if (ATTrackingStatusBinding.GetAuthorizationTrackingStatus() !=
                    ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED) return;
            }
#else
            await Task.CompletedTask;
#endif
        }

        public Task<bool> ShowRewardedAsync(string placement)
        {
            const string format = AdFormats.Rewarded;
            var result = new TaskCompletionSource<bool>();
            if (!RewardedReady)
            {
                Raise(TelemetryEvents.AdShowFailed, format, placement, NotReady);
                _rewardedRetry.Restart();
                LoadRewarded();
                result.SetResult(false);
                return result.Task;
            }
            bool earned = false;
            RewardedAd ad = _rewarded;
            _rewarded = null;
            ad.OnAdImpressionRecorded += () => OnMain(() => Raise(TelemetryEvents.AdShown, format, placement));
            ad.OnAdClicked += () => OnMain(() => Raise(TelemetryEvents.AdClicked, format, placement));
            ad.OnAdPaid += value => OnMain(() => Paid(format, placement, value, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () => OnMain(() =>
            {
                if (earned) Raise(TelemetryEvents.AdRewarded, format, placement);
                Raise(TelemetryEvents.AdClosed, format, placement);
                ad.Destroy();
                LoadRewarded();
                result.TrySetResult(earned);
            });
            ad.OnAdFullScreenContentFailed += error => OnMain(() =>
            {
                Raise(TelemetryEvents.AdShowFailed, format, placement, error?.GetCode());
                ad.Destroy();
                LoadRewarded();
                result.TrySetResult(false);
            });
            // Not through OnMain: it only sets a flag, and must be set before the queued close reads it.
            ad.Show(_ => earned = true);
            return result.Task;
        }

        public Task<bool> ShowInterstitialAsync(string placement)
        {
            const string format = AdFormats.Interstitial;
            var result = new TaskCompletionSource<bool>();
            if (_interstitial == null || !_interstitial.CanShowAd())
            {
                // A break where an ad was due but none was loaded: lost revenue worth knowing about.
                Raise(TelemetryEvents.AdShowFailed, format, placement, NotReady);
                _interstitialRetry.Restart();
                LoadInterstitial();
                result.SetResult(false);
                return result.Task;
            }
            InterstitialAd ad = _interstitial;
            _interstitial = null;
            ad.OnAdImpressionRecorded += () => OnMain(() => Raise(TelemetryEvents.AdShown, format, placement));
            ad.OnAdClicked += () => OnMain(() => Raise(TelemetryEvents.AdClicked, format, placement));
            ad.OnAdPaid += value => OnMain(() => Paid(format, placement, value, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () => OnMain(() =>
            {
                Raise(TelemetryEvents.AdClosed, format, placement);
                ad.Destroy();
                LoadInterstitial();
                result.TrySetResult(true);
            });
            ad.OnAdFullScreenContentFailed += error => OnMain(() =>
            {
                Raise(TelemetryEvents.AdShowFailed, format, placement, error?.GetCode());
                ad.Destroy();
                LoadInterstitial();
                result.TrySetResult(false);
            });
            ad.Show();
            return result.Task;
        }

        /// <summary>Banners appear on menus only; the router hides them for gameplay screens.</summary>
        public void ShowBanner()
        {
            _bannerWanted = true;
            if (!IsInitialized) return;
            if (_banner == null)
            {
                const string format = AdFormats.Banner;
                BannerView banner = _banner = new BannerView(_config.Banner, AdSize.Banner, AdPosition.Bottom);
                var clock = Stopwatch.StartNew();
                // Banners refresh by themselves: later loads report ad_loaded without a new ad_requested.
                banner.OnBannerAdLoaded += () => OnMain(() => Raise(TelemetryEvents.AdLoaded, format, latencyMs: clock.ElapsedMilliseconds));
                banner.OnBannerAdLoadFailed += error => OnMain(() => Raise(TelemetryEvents.AdLoadFailed, format, errorCode: error?.GetCode()));
                banner.OnAdImpressionRecorded += () => OnMain(() => Raise(TelemetryEvents.AdShown, format, AdPlacements.Menu));
                banner.OnAdClicked += () => OnMain(() => Raise(TelemetryEvents.AdClicked, format, AdPlacements.Menu));
                banner.OnAdPaid += value => OnMain(() => Paid(format, AdPlacements.Menu, value, banner.GetResponseInfo()));
                Raise(TelemetryEvents.AdRequested, format);
                banner.LoadAd(new AdRequest());
            }
            _banner.Show();
        }

        public void HideBanner()
        {
            _bannerWanted = false;
            _banner?.Hide();
        }

        public void ShowPrivacyOptions()
        {
            ConsentForm.ShowPrivacyOptionsForm(error => OnMain(() =>
            {
                if (error != null) Debug.LogWarning("Privacy options form failed: " + error.Message);
            }));
        }

        private void LoadRewarded()
        {
            if (!IsInitialized || _rewarded != null || _rewardedLoading) return;
            _rewardedLoading = true;
            const string format = AdFormats.Rewarded;
            Raise(TelemetryEvents.AdRequested, format);
            var clock = Stopwatch.StartNew();
            RewardedAd.Load(_config.Rewarded, new AdRequest(), (ad, error) => OnMain(() =>
            {
                _rewardedLoading = false;
                if (error != null || ad == null)
                {
                    Debug.Log("Rewarded load failed: " + error?.GetMessage());
                    Raise(TelemetryEvents.AdLoadFailed, format, errorCode: error?.GetCode());
                    LoadLater(LoadRewarded, _rewardedRetry.Failed());
                    return;
                }
                Raise(TelemetryEvents.AdLoaded, format, latencyMs: clock.ElapsedMilliseconds);
                _rewardedRetry.Loaded();
                _rewarded = ad;
            }));
        }

        private void LoadInterstitial()
        {
            if (!IsInitialized || _interstitial != null || _interstitialLoading) return;
            _interstitialLoading = true;
            const string format = AdFormats.Interstitial;
            Raise(TelemetryEvents.AdRequested, format);
            var clock = Stopwatch.StartNew();
            InterstitialAd.Load(_config.Interstitial, new AdRequest(), (ad, error) => OnMain(() =>
            {
                _interstitialLoading = false;
                if (error != null || ad == null)
                {
                    Debug.Log("Interstitial load failed: " + error?.GetMessage());
                    Raise(TelemetryEvents.AdLoadFailed, format, errorCode: error?.GetCode());
                    LoadLater(LoadInterstitial, _interstitialRetry.Failed());
                    return;
                }
                Raise(TelemetryEvents.AdLoaded, format, latencyMs: clock.ElapsedMilliseconds);
                _interstitialRetry.Loaded();
                _interstitial = ad;
            }));
        }

        /// <summary>
        /// Asks again after a no-fill, so an ad can be ready by the next break. Load callbacks go
        /// through OnMain, so this continues on Unity's main thread. Null: out of tries until the next break.
        /// </summary>
        private static async void LoadLater(Action load, double? seconds)
        {
            if (seconds == null) return;
            await Task.Delay(TimeSpan.FromSeconds(seconds.Value));
            load();
        }

        /// <summary>
        /// Runs an SDK callback in Unity's next Update. Android calls back on its own threads, and
        /// these touch Unity, the telemetry queue and the game's state. Replaces the obsolete
        /// MobileAds.RaiseAdEventsOnUnityMainThread, which did the same through the same queue.
        /// </summary>
        private static void OnMain(Action callback) => MobileAdsEventExecutor.ExecuteInUpdate(callback);

        // --- telemetry ---------------------------------------------------------------------------

        /// <summary>Error code for "asked to show, but nothing was loaded" (not an SDK code).</summary>
        private const int NotReady = -1;

        private void Raise(string name, string format, string placement = null, int? errorCode = null, long? latencyMs = null) =>
            AdEvent?.Invoke(new AdEvent(name, format, placement, errorCode, latencyMs));

        /// <summary>Impression-level revenue (an estimate; AdMob's reports are the source of truth).</summary>
        private void Paid(string format, string placement, AdValue value, ResponseInfo info)
        {
            string source = null;
            try
            {
                source = info?.GetLoadedAdapterResponseInfo()?.AdSourceName;
            }
            catch (Exception)
            {
                // Response info is best effort; the revenue is what matters.
            }
            AdEvent?.Invoke(new AdEvent(TelemetryEvents.AdPaid, format, placement, valueMicros: value.Value,
                currency: value.CurrencyCode, precision: value.Precision.ToString(), source: source));
        }
    }
}
#endif
