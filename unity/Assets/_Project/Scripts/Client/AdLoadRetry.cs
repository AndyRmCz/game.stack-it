namespace StackIt.Client
{
    /// <summary>
    /// When to ask AdMob again after a load came back empty. Without it the next try waited for the
    /// next ad break, too late for that break: on Android 22 breaks in a row found nothing loaded.
    /// The delays grow and stop after a few tries, as Google asks; a break starts them over.
    /// </summary>
    public sealed class AdLoadRetry
    {
        private readonly RetryPolicy _policy;
        private int _failures;

        public AdLoadRetry(RetryPolicy policy = null)
        {
            _policy = policy ?? new RetryPolicy(maxAttempts: 6, baseDelaySeconds: 20, maxDelaySeconds: 300);
        }

        /// <returns>Seconds to wait before loading again, or null to wait for the next break.</returns>
        public double? Failed()
        {
            _failures++;
            return _policy.CanRetry(_failures) ? _policy.DelaySeconds(_failures) : (double?)null;
        }

        public void Loaded() => _failures = 0;

        /// <summary>A break found nothing loaded and asked for one: a fresh round of tries.</summary>
        public void Restart() => _failures = 0;
    }
}
