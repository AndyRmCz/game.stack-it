using System;

namespace StackIt.Client
{
    /// <summary>The app picked in the share sheet, as the native side reports it.</summary>
    public readonly struct ShareChoice
    {
        /// <summary>Android package or iOS activity type; "" when the sheet was closed.</summary>
        public readonly string Id;

        /// <summary>iOS: whether it was sent. Android only says which app was picked: null.</summary>
        public readonly bool? Completed;

        public ShareChoice(string id, bool? completed)
        {
            Id = id;
            Completed = completed;
        }
    }

    /// <summary>
    /// Where challenges go: the WhatsApp button's link, and which app players pick in the share
    /// sheet (share_app telemetry), to learn whether Facebook or others deserve their own button.
    /// </summary>
    public static class ShareApps
    {
        /// <summary>The server's limit for a telemetry string.</summary>
        public const int MaxId = 64;

        /// <summary>
        /// WhatsApp's own share link (Android and iOS, no SDK). Text only, no image: WhatsApp then
        /// shows the link's preview card with the score.
        /// </summary>
        public static string WhatsAppUrl(string text, string url) =>
            "https://wa.me/?text=" + Uri.EscapeDataString(text + "\n" + url);

        /// <summary>
        /// Native message "completed|id": completed is 1 or 0 (iOS) or empty (Android, which only
        /// reports the pick).
        /// </summary>
        public static ShareChoice Parse(string message)
        {
            message = message ?? "";
            int bar = message.IndexOf('|');
            string flag = bar < 0 ? "" : message.Substring(0, bar);
            string id = bar < 0 ? message : message.Substring(bar + 1);
            if (id.Length > MaxId) id = id.Substring(0, MaxId);
            bool? completed = flag == "1" ? true : flag == "0" ? false : (bool?)null;
            return new ShareChoice(id, completed);
        }

        /// <summary>A stable name per app across Android packages and iOS share extensions.</summary>
        public static string Family(string id)
        {
            if (string.IsNullOrEmpty(id)) return "none";
            string s = id.ToLowerInvariant();
            if (s.Contains("whatsapp")) return "whatsapp";
            if (s.Contains("telegram") || s.Contains("telegra.")) return "telegram"; // before messenger: org.telegram.messenger
            if (s.Contains("facebook.orca") || s.Contains("facebook.messenger")) return "messenger";
            if (s.Contains("facebook")) return "facebook";
            if (s.Contains("instagram")) return "instagram";
            if (s.Contains("musically") || s.Contains("ugc.trill") || s.Contains("tiktok") || s.Contains("aweme")) return "tiktok";
            if (s.Contains("twitter")) return "x";
            if (s.Contains("snapchat")) return "snapchat";
            if (s.Contains("messaging") || s.EndsWith("activity.message") || s.Contains(".mms")) return "sms";
            if (s.Contains("copytopasteboard")) return "copy";
            return "other";
        }
    }
}
