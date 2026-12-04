using System;
using NUnit.Framework;
using StackIt.Client;

namespace StackIt.Tests
{
    public class ReleaseVersionTests
    {
        private static Func<string, string> Env(string value) =>
            name => name == ReleaseVersion.Variable ? value : null;

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void UnsetKeepsThePlayerSettingsVersion(string value)
        {
            Assert.IsNull(ReleaseVersion.Read(Env(value)));
        }

        [TestCase("0.1.8", "0.1.8")]
        [TestCase(" 1.2.3 ", "1.2.3")]
        [TestCase("2.0", "2.0")]
        [TestCase("3", "3")]
        public void TheVariableIsTheVersion(string value, string version)
        {
            Assert.AreEqual(version, ReleaseVersion.Read(Env(value)));
        }

        [TestCase("v0.1.8")]
        [TestCase("0.1.8.1")]
        [TestCase("0.1.a")]
        [TestCase("0..1")]
        [TestCase("0.1.")]
        [TestCase("0,1,8")]
        public void AVersionAppleRefusesFailsTheBuild(string value)
        {
            var e = Assert.Throws<InvalidOperationException>(() => ReleaseVersion.Read(Env(value)));
            StringAssert.Contains(ReleaseVersion.Variable, e.Message);
        }
    }
}
