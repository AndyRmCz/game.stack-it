using System;
using NUnit.Framework;
using StackIt.Client;

namespace StackIt.Tests
{
    public class ShareAppsTests
    {
        [Test]
        public void TheWhatsAppLinkCarriesTheTextAndTheLinkOnItsOwnLine()
        {
            string link = ShareApps.WhatsAppUrl("Apilé 12 en Milli. ¿Me superas? Código K7QX9PA", "https://milli.example/c/K7QX9PA?a=1&b=2");

            StringAssert.StartsWith("https://wa.me/?text=", link);
            string text = link.Substring("https://wa.me/?text=".Length);
            StringAssert.DoesNotContain(" ", text);
            StringAssert.DoesNotContain("&", text, "an & would cut the message short");
            StringAssert.DoesNotContain("?", text);
            Assert.AreEqual("Apilé 12 en Milli. ¿Me superas? Código K7QX9PA\nhttps://milli.example/c/K7QX9PA?a=1&b=2", Uri.UnescapeDataString(text));
        }

        [TestCase("com.whatsapp", "whatsapp")]
        [TestCase("com.whatsapp.w4b", "whatsapp")]
        [TestCase("net.whatsapp.WhatsApp.ShareExtension", "whatsapp")]
        [TestCase("com.facebook.katana", "facebook")]
        [TestCase("com.facebook.Facebook.ShareExtension", "facebook")]
        [TestCase("com.facebook.orca", "messenger")]
        [TestCase("com.facebook.Messenger.ShareExtension", "messenger")]
        [TestCase("com.instagram.android", "instagram")]
        [TestCase("com.burbn.instagram.shareextension", "instagram")]
        [TestCase("com.zhiliaoapp.musically", "tiktok")]
        [TestCase("com.ss.android.ugc.trill", "tiktok")]
        [TestCase("org.telegram.messenger", "telegram")]
        [TestCase("ph.telegra.Telegraph.Share", "telegram")]
        [TestCase("com.twitter.android", "x")]
        [TestCase("com.snapchat.android", "snapchat")]
        [TestCase("com.google.android.apps.messaging", "sms")]
        [TestCase("com.apple.UIKit.activity.Message", "sms")]
        [TestCase("com.apple.UIKit.activity.CopyToPasteboard", "copy")]
        [TestCase("com.example.notes", "other")]
        [TestCase("", "none")]
        [TestCase(null, "none")]
        public void EachAppIsCountedUnderItsFamily(string id, string family)
        {
            Assert.AreEqual(family, ShareApps.Family(id));
        }

        [Test]
        public void IOSSaysWhetherTheShareWasSent()
        {
            ShareChoice sent = ShareApps.Parse("1|net.whatsapp.WhatsApp.ShareExtension");
            ShareChoice cancelled = ShareApps.Parse("0|");

            Assert.AreEqual("net.whatsapp.WhatsApp.ShareExtension", sent.Id);
            Assert.AreEqual(true, sent.Completed);
            Assert.AreEqual("", cancelled.Id);
            Assert.AreEqual(false, cancelled.Completed);
        }

        [Test]
        public void AndroidOnlyKnowsWhichAppWasPicked()
        {
            ShareChoice picked = ShareApps.Parse("|com.facebook.katana");

            Assert.AreEqual("com.facebook.katana", picked.Id);
            Assert.IsNull(picked.Completed);
        }

        [Test]
        public void AnIdTooLongForTelemetryIsCut()
        {
            ShareChoice choice = ShareApps.Parse("1|" + new string('a', 100));

            Assert.AreEqual(ShareApps.MaxId, choice.Id.Length, "the server rejects props over 64 characters");
        }

        [Test]
        public void ANoteIsOnlyForAppsThatDropTheText()
        {
            Assert.IsFalse(ShareNote.For("whatsapp").HasValue, "WhatsApp gets the link in the message itself");
        }
    }
}
