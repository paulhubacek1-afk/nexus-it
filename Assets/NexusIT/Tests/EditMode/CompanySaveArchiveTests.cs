using System;
using System.IO;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    public class CompanySaveArchiveTests
    {
        string dir, auto;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "NexusIT-archive-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            auto = Path.Combine(dir, "autosave.json");
        }

        [TearDown]
        public void CleanUp() => Directory.Delete(dir, true);

        [Test]
        public void PriorCompaniesSurviveNewAutoSaves_AndPartialArchivesAreIgnored()
        {
            Assert.IsNull(CompanySaveArchive.Latest(dir));
            CompanySaveArchive.PreserveAutosave(dir);
            File.WriteAllText(auto, "company A");
            CompanySaveArchive.PreserveAutosave(dir);
            var first = CompanySaveArchive.Latest(dir);
            Assert.AreEqual("company A", File.ReadAllText(first));
            File.WriteAllText(auto, "company B");
            CompanySaveArchive.PreserveAutosave(dir);
            var second = CompanySaveArchive.Latest(dir);
            File.WriteAllText(auto, "company C");
            File.WriteAllText(auto, "company C updated");
            File.WriteAllText(Path.Combine(dir, "previous-companies", "company-999999.json.tmp"), "incomplete");
            Assert.AreNotEqual(first, second);
            Assert.AreEqual("company A", File.ReadAllText(first));
            Assert.AreEqual("company B", File.ReadAllText(second));
            Assert.AreEqual(second, CompanySaveArchive.Latest(dir));
            Assert.AreEqual("company C updated", File.ReadAllText(auto));
        }

        [Test]
        public void ArchiveFailureLeavesAutosaveUnchanged()
        {
            File.WriteAllText(auto, "company A");
            // Prevent the archive directory being created without relying on OS permissions.
            File.WriteAllText(Path.Combine(dir, "previous-companies"), "blocking file");
            Assert.Throws<IOException>(() => CompanySaveArchive.PreserveAutosave(dir));
            Assert.AreEqual("company A", File.ReadAllText(auto));
        }
    }
}
