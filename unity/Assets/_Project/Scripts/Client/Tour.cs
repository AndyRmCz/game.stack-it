using System;
using System.Collections.Generic;

namespace StackIt.Client
{
    /// <summary>A tip Blocky gives once, pointing at the button it is about.</summary>
    public enum TourTip
    {
        Challenge,  // the result screen's "Challenge a friend": the link goes to any chat or story
        Code,       // Home's "Got a challenge code?"
        FriendCode, // Friends: your code and Share
    }

    /// <summary>Where a tip can show.</summary>
    public enum TourSpot
    {
        Home,
        Result,
        Friends,
    }

    /// <summary>What the player has done so far, so a tip never explains something they already use.</summary>
    public struct TourFacts
    {
        public bool HasPlayed;
        /// <summary>The run on the result screen is verified, so Challenge works right now.</summary>
        public bool CanShare;
        public bool HasShared;
        public bool UsedCode;
        public bool HasFriends;
    }

    /// <summary>
    /// Blocky's tour: a short intro for brand-new players, then one tip at the moment each one
    /// helps, at most once, and never for something the player already does. Kept on the device.
    /// </summary>
    public sealed class Tour
    {
        public const string StoreKey = "stackit.tour";
        private const string Intro = "intro";

        private readonly IKeyValueStore _store;
        private readonly HashSet<string> _done = new HashSet<string>();

        public Tour(IKeyValueStore store)
        {
            _store = store;
            string saved = store.GetString(StoreKey);
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string item in saved.Split(',')) _done.Add(item);
        }

        /// <summary>
        /// True: show the intro now; it comes back until <see cref="FinishIntro"/>. Someone who has
        /// already played skips it for good.
        /// </summary>
        public bool StartIntro(bool hasPlayed)
        {
            if (_done.Contains(Intro)) return false;
            if (!hasPlayed) return true;
            FinishIntro();
            return false;
        }

        public void FinishIntro() => Mark(Intro);

        /// <summary>The tip due on this spot, or null. It stays due until <see cref="Done"/>.</summary>
        public TourTip? Next(TourSpot spot, TourFacts facts)
        {
            switch (spot)
            {
                case TourSpot.Result when facts.CanShare && !facts.HasShared:
                    return Open(TourTip.Challenge);
                case TourSpot.Home when facts.HasPlayed && !facts.UsedCode:
                    return Open(TourTip.Code);
                case TourSpot.Friends when !facts.HasFriends:
                    return Open(TourTip.FriendCode);
                default:
                    return null;
            }
        }

        /// <summary>The tip was shown, or the player did what it is about: it never shows again.</summary>
        public void Done(TourTip tip) => Mark(tip.ToString());

        private TourTip? Open(TourTip tip) => _done.Contains(tip.ToString()) ? (TourTip?)null : tip;

        private void Mark(string item)
        {
            if (!_done.Add(item)) return;
            _store.SetString(StoreKey, string.Join(",", _done));
        }

        public static string LineKey(TourTip tip)
        {
            switch (tip)
            {
                case TourTip.Challenge: return "tour.challenge";
                case TourTip.Code: return "tour.code";
                case TourTip.FriendCode: return "tour.friend_code";
                default: throw new ArgumentOutOfRangeException(nameof(tip), tip, null);
            }
        }

        public static MascotMood Mood(TourTip tip)
        {
            switch (tip)
            {
                case TourTip.Challenge: return MascotMood.Rally;
                case TourTip.Code: return MascotMood.Smug;
                case TourTip.FriendCode: return MascotMood.Joy;
                default: throw new ArgumentOutOfRangeException(nameof(tip), tip, null);
            }
        }
    }
}
