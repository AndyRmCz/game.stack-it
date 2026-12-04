using System;
using System.Text.RegularExpressions;

namespace StackIt.Client
{
    /// <summary>
    /// The version players see, from the cloud build's APP_VERSION variable, so a release doesn't
    /// need a commit of ProjectSettings.asset: a build of the committed 0.1.3 was refused because
    /// App Store Connect had closed that version. Unset keeps Player Settings. A shape Apple refuses
    /// fails the build before it spends Mac minutes.
    /// </summary>
    public static class ReleaseVersion
    {
        public const string Variable = "APP_VERSION";

        // CFBundleShortVersionString: one to three period-separated integers.
        private static readonly Regex Shape = new Regex(@"^\d+(\.\d+){0,2}$");

        /// <returns>The version, or null when the variable isn't set.</returns>
        public static string Read(Func<string, string> env)
        {
            string value = env(Variable)?.Trim();
            if (string.IsNullOrEmpty(value)) return null;
            if (!Shape.IsMatch(value))
                throw new InvalidOperationException(Variable + " '" + value + "' must be one to three numbers separated by dots, like 0.1.8");
            return value;
        }
    }
}
