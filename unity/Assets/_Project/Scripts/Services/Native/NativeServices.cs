using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StackIt.Services.Native
{
    public sealed class NativeHaptics : IHaptics
    {
        public bool Enabled { get; set; } = true;

        public void Play(HapticKind kind)
        {
            if (!Enabled) return;
            switch (Application.platform)
            {
                case RuntimePlatform.IPhonePlayer:
                    IosNative._StackItHaptic((int)kind);
                    break;
                case RuntimePlatform.Android:
                    using (AndroidJavaObject activity = AndroidNative.Activity())
                        AndroidNative.CallStatic("Haptics", "play", activity, (int)kind);
                    break;
            }
        }
    }

    public sealed class NativeShareService : IShareService
    {
        private readonly string _facebookAppId;

        public NativeShareService(string facebookAppId = "") => _facebookAppId = facebookAppId ?? "";

        public void ShareTo(ShareTarget target, string text, string url, string filePath)
        {
            string message = text + "\n" + url;
            switch (target)
            {
                case ShareTarget.TikTok when Application.platform == RuntimePlatform.Android:
                    using (AndroidJavaObject activity = AndroidNative.Activity())
                        AndroidNative.CallStatic("ShareBridge", "shareToTikTok", activity, message, filePath ?? "");
                    return;
                case ShareTarget.InstagramStory when Application.platform == RuntimePlatform.Android:
                    using (AndroidJavaObject activity = AndroidNative.Activity())
                        AndroidNative.CallStatic("ShareBridge", "shareToInstagramStory", activity, _facebookAppId, message, filePath ?? "");
                    return;
                case ShareTarget.WhatsApp:
                    // wa.me opens WhatsApp when installed (its web page otherwise); text only, so
                    // WhatsApp shows the link's preview card.
                    Application.OpenURL(Client.ShareApps.WhatsAppUrl(text, url));
                    return;
                case ShareTarget.InstagramStory when Application.platform == RuntimePlatform.IPhonePlayer:
                    IosNative._StackItShareInstagramStory(_facebookAppId, text, url, filePath ?? "");
                    return;
                default:
                    // TikTok on iOS needs its Share Kit SDK (not added yet): the sheet lists TikTok anyway.
                    Share(text, url, filePath);
                    return;
            }
        }

        public void Share(string text, string url, string filePath)
        {
            _ = NativeCallbacks.Instance; // the sheet reports the picked app to it (OnShareChosen)
            switch (Application.platform)
            {
                case RuntimePlatform.IPhonePlayer:
                    IosNative._StackItShare(text, url, filePath ?? "");
                    break;
                case RuntimePlatform.Android:
                    using (AndroidJavaObject activity = AndroidNative.Activity())
                        AndroidNative.CallStatic("ShareBridge", "share", activity, text + "\n" + url, filePath ?? "");
                    break;
                default:
                    GUIUtility.systemCopyBuffer = text + " " + url; // editor / desktop: copy the link
                    Debug.Log($"[Share] {text} {url} {filePath}");
                    break;
            }
        }
    }

    /// <summary>Sign in with Apple (iOS) and Google (Credential Manager on Android, GoogleSignIn on iOS).</summary>
    public sealed class NativeSignInService : ISignInService
    {
        private readonly string _googleWebClientId;
        private readonly string _googleIosClientId;

        public NativeSignInService(string googleWebClientId, string googleIosClientId)
        {
            _googleWebClientId = googleWebClientId;
            _googleIosClientId = googleIosClientId;
        }

        public bool IsAvailable(SignInProvider provider)
        {
            switch (Application.platform)
            {
                case RuntimePlatform.IPhonePlayer:
                    return provider == SignInProvider.Apple ||
                           (!string.IsNullOrEmpty(_googleIosClientId) && IosNative._StackItGoogleAvailable());
                case RuntimePlatform.Android:
                    return provider == SignInProvider.Google && !string.IsNullOrEmpty(_googleWebClientId);
                default:
                    return false;
            }
        }

        public async Task<ProviderToken> SignInAsync(SignInProvider provider)
        {
            if (!IsAvailable(provider)) throw new ApiException(0, "provider_unavailable", "Sign-in is not available");
            string nonce = NewNonce();
            Task<string> result = NativeCallbacks.Instance.Expect("signin");

            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                // Apple embeds SHA-256(nonce) in the token; the backend hashes the raw value to compare.
                if (provider == SignInProvider.Apple) IosNative._StackItSignInApple(Sha256Hex(nonce));
                else
                {
                    IosNative._StackItSignInGoogle(_googleIosClientId);
                    nonce = null; // the iOS GoogleSignIn flow used here does not carry a nonce
                }
            }
            else
            {
                using (AndroidJavaObject activity = AndroidNative.Activity())
                    AndroidNative.CallStatic("GoogleSignInBridge", "signIn", activity, _googleWebClientId, nonce);
            }

            JObject json = JObject.Parse(await result);
            string token = (string)json["id_token"];
            if (string.IsNullOrEmpty(token))
            {
                string error = (string)json["error"] ?? "sign_in_failed";
                // In logcat: Credential Manager's own reason (no account, app not registered with Google...).
                if (error != "cancelled") Debug.LogWarning($"{provider} sign-in failed: {error}");
                throw new ApiException(0, error == "cancelled" ? "sign_in_cancelled" : "sign_in_failed", error);
            }
            return new ProviderToken(token, nonce, (string)json["authorization_code"]);
        }

        private static string NewNonce()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static string Sha256Hex(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    /// <summary>Play Install Referrer: carries the challenge code through a fresh Android install.</summary>
    public static class InstallReferrer
    {
        public static void Request()
        {
            if (!AndroidNative.IsDevice) return;
            // The answer comes back to this object: without it the challenge code was dropped
            // ("SendMessage: object StackItNative not found") unless sign-in had created it.
            _ = NativeCallbacks.Instance;
            using (AndroidJavaObject activity = AndroidNative.Activity())
                AndroidNative.CallStatic("InstallReferrerBridge", "fetch", activity);
        }
    }
}
