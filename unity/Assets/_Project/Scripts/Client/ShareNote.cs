namespace StackIt.Client
{
    /// <summary>
    /// What Blocky tells the player before a challenge goes to an app that keeps the image but
    /// drops the text (Instagram, TikTok): the link is in the clipboard and where to paste it. A
    /// toast was missed: the other app opened over it at once.
    /// </summary>
    public readonly struct ShareNote
    {
        public const string TitleKey = "share.note_title";

        public readonly string BodyKey;
        public readonly string GoKey;

        private ShareNote(string bodyKey, string goKey)
        {
            BodyKey = bodyKey;
            GoKey = goKey;
        }

        /// <param name="source">The share_tap source: instagram, tiktok or end_card.</param>
        /// <returns>Null when the link travels in the shared text (the share sheet).</returns>
        public static ShareNote? For(string source)
        {
            switch (source)
            {
                case "instagram": return new ShareNote("share.note_instagram", "share.open_instagram");
                case "tiktok": return new ShareNote("share.note_tiktok", "share.open_tiktok");
                default: return null;
            }
        }
    }
}
