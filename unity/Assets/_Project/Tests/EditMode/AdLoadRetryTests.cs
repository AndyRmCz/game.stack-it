using NUnit.Framework;
using StackIt.Client;

namespace StackIt.Tests
{
    public class AdLoadRetryTests
    {
        private static AdLoadRetry Retry() => new AdLoadRetry(new RetryPolicy(maxAttempts: 4, baseDelaySeconds: 15, maxDelaySeconds: 60, random: () => 1.0));

        [Test]
        public void ANoFillIsTriedAgainLaterAndLaterUpToTheCap()
        {
            AdLoadRetry retry = Retry();

            Assert.AreEqual(15, retry.Failed());
            Assert.AreEqual(30, retry.Failed());
            Assert.AreEqual(60, retry.Failed());
        }

        [Test]
        public void AfterTheLastTryItWaitsForTheNextBreak()
        {
            AdLoadRetry retry = Retry();
            for (int i = 0; i < 3; i++) retry.Failed();

            Assert.IsNull(retry.Failed(), "endless retries would hammer AdMob for an ad it doesn't have");
        }

        [Test]
        public void ALoadedAdStartsTheDelaysOver()
        {
            AdLoadRetry retry = Retry();
            retry.Failed();
            retry.Failed();

            retry.Loaded();

            Assert.AreEqual(15, retry.Failed());
        }

        [Test]
        public void ABreakThatFoundNothingStartsTheDelaysOver()
        {
            AdLoadRetry retry = Retry();
            for (int i = 0; i < 4; i++) retry.Failed();

            retry.Restart();

            Assert.AreEqual(15, retry.Failed());
        }
    }
}
