using System.IO;
using System.Linq;
using NUnit.Framework;
using StackIt.Client;

namespace StackIt.Tests
{
    public class ShareNoteTests
    {
        [Test]
        public void InstagramGetsTheLinkStickerSteps()
        {
            ShareNote? note = ShareNote.For("instagram");

            Assert.IsTrue(note.HasValue, "Instagram drops the text: the player must be told where the copied link goes");
            Assert.AreEqual("share.note_instagram", note.Value.BodyKey);
            Assert.AreEqual("share.open_instagram", note.Value.GoKey);
        }

        [Test]
        public void TikTokGetsWhereToPasteTheLink()
        {
            ShareNote? note = ShareNote.For("tiktok");

            Assert.IsTrue(note.HasValue);
            Assert.AreEqual("share.note_tiktok", note.Value.BodyKey);
            Assert.AreEqual("share.open_tiktok", note.Value.GoKey);
        }

        [Test]
        public void TheShareSheetNeedsNoNoteBecauseTheLinkIsInTheText()
        {
            Assert.IsFalse(ShareNote.For("end_card").HasValue);
        }

        [Test]
        public void EveryNoteIsInTheStringTableInBothLanguages()
        {
            StringsCsv table = StringsCsv.Parse(File.ReadAllText(Path.Combine(TestPaths.ResourcesDir(), "strings.csv")));
            var keys = new[] { "instagram", "tiktok" }
                .Select(s => ShareNote.For(s).Value)
                .SelectMany(n => new[] { ShareNote.TitleKey, n.BodyKey, n.GoKey })
                .ToList();

            Assert.That(keys.Where(k => table.Get("en", k) == null), Is.Empty);
            Assert.That(keys.Where(k => table.Get("es", k) == null), Is.Empty);
        }
    }
}
