using NUnit.Framework;
using StackIt.Client;

namespace StackIt.Tests
{
    public class TourTests
    {
        private static readonly TourFacts NewPlayer = new TourFacts();
        private static readonly TourFacts AfterFirstRun = new TourFacts { HasPlayed = true, CanShare = true };

        [Test]
        public void ANewPlayerGetsTheIntroOnceEvenAcrossRestarts()
        {
            var store = new MemoryKeyValueStore();
            var tour = new Tour(store);

            Assert.IsTrue(tour.StartIntro(hasPlayed: false));
            Assert.IsTrue(tour.StartIntro(hasPlayed: false), "closed the app mid-intro: it comes back");
            tour.FinishIntro();

            Assert.IsFalse(tour.StartIntro(hasPlayed: false));
            Assert.IsFalse(new Tour(store).StartIntro(hasPlayed: false));
        }

        [Test]
        public void SomeoneWhoAlreadyPlayedSkipsTheIntro()
        {
            var store = new MemoryKeyValueStore();

            Assert.IsFalse(new Tour(store).StartIntro(hasPlayed: true));
            Assert.IsFalse(new Tour(store).StartIntro(hasPlayed: false), "a wiped best later doesn't bring it back");
        }

        [Test]
        public void TheResultScreenPointsAtChallengeOnceTheRunCanBeShared()
        {
            var store = new MemoryKeyValueStore();
            var tour = new Tour(store);

            Assert.IsNull(tour.Next(TourSpot.Result, new TourFacts { HasPlayed = true }), "still verifying: nothing to share yet");
            Assert.AreEqual(TourTip.Challenge, tour.Next(TourSpot.Result, AfterFirstRun));
            Assert.AreEqual(TourTip.Challenge, tour.Next(TourSpot.Result, AfterFirstRun), "left before it showed: still due");
            tour.Done(TourTip.Challenge);
            Assert.IsNull(tour.Next(TourSpot.Result, AfterFirstRun), "each tip once");
            Assert.IsNull(new Tour(store).Next(TourSpot.Result, AfterFirstRun));
        }

        [Test]
        public void AlreadySharedMeansNoChallengeTip()
        {
            var facts = new TourFacts { HasPlayed = true, CanShare = true, HasShared = true };

            Assert.IsNull(new Tour(new MemoryKeyValueStore()).Next(TourSpot.Result, facts));
        }

        [Test]
        public void DoingTheThingCountsAsTheTip()
        {
            var store = new MemoryKeyValueStore();
            new Tour(store).Done(TourTip.Challenge);

            Assert.IsNull(new Tour(store).Next(TourSpot.Result, AfterFirstRun));
        }

        [Test]
        public void HomePointsAtTheCodeEntryOnlyAfterTheFirstRun()
        {
            var tour = new Tour(new MemoryKeyValueStore());

            Assert.IsNull(tour.Next(TourSpot.Home, NewPlayer), "Play comes first");
            Assert.IsNull(tour.Next(TourSpot.Home, new TourFacts { HasPlayed = true, UsedCode = true }));
            Assert.AreEqual(TourTip.Code, tour.Next(TourSpot.Home, new TourFacts { HasPlayed = true }));
        }

        [Test]
        public void FriendsPointsAtYourCodeUntilYouHaveAFriend()
        {
            Assert.IsNull(new Tour(new MemoryKeyValueStore()).Next(TourSpot.Friends, new TourFacts { HasFriends = true }));
            Assert.AreEqual(TourTip.FriendCode, new Tour(new MemoryKeyValueStore()).Next(TourSpot.Friends, NewPlayer));
        }

        [Test]
        public void EachScreenOnlyGivesItsOwnTip()
        {
            var everything = new TourFacts { HasPlayed = true, CanShare = true };
            var tour = new Tour(new MemoryKeyValueStore());

            Assert.AreEqual(TourTip.Code, tour.Next(TourSpot.Home, everything));
            Assert.AreEqual(TourTip.Challenge, tour.Next(TourSpot.Result, everything));
            Assert.AreEqual(TourTip.FriendCode, tour.Next(TourSpot.Friends, everything));
        }

        [Test]
        public void EveryTipHasALineAndAMood()
        {
            foreach (TourTip tip in new[] { TourTip.Challenge, TourTip.Code, TourTip.FriendCode })
            {
                StringAssert.StartsWith("tour.", Tour.LineKey(tip));
                Assert.DoesNotThrow(() => Tour.Mood(tip));
            }
        }
    }
}
