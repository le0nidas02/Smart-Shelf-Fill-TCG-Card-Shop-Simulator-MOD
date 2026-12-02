using System;
using System.IO;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>Readable error reports (ErrorReport).</summary>
    public class ErrorReportTests
    {
        [Fact]
        public void Report_ContainsEverythingNeededToUnderstandTheProblem()
        {
            Exception error = Record.Exception(() => ThrowingHelper.Fail());
            Assert.NotNull(error);

            string report = ErrorReport.Build(error, new ErrorContext
            {
                ModVersion = "0.4.0",
                GameInfo = "1.07 (file bc83eec70f3f..., Match)",
                RunId = 7,
                Action = "Fill on sales slot #0 in Shelf 'CabinetA88' (EXTeamMagmavsTeamAquaBoosterBox)",
                RecentSteps = new[] { "01:45:00.001  Target: sales slot #0", "01:45:00.002  Box 1/3: 8 item(s), closed" },
                Time = new DateTime(2026, 12, 1, 1, 45, 0)
            });

            Assert.Contains("ERROR REPORT (run #7)", report);
            Assert.Contains("2026-12-01 01:45:00", report);
            Assert.Contains("0.4.0", report);
            Assert.Contains("1.07", report);
            Assert.Contains("CabinetA88", report);
            Assert.Contains("Box 1/3: 8 item(s), closed", report);
            Assert.Contains("System.InvalidOperationException: test error from the mod", report);
            Assert.Contains("Location in the mod:", report);
            Assert.Contains("ThrowingHelper.Fail", report);
            Assert.Contains("The game keeps running normally", report);
        }

        [Fact]
        public void InnerExceptions_AreListedAsCauses()
        {
            var error = new InvalidOperationException("outer", new NullReferenceException("inner"));

            string report = ErrorReport.Build(error, new ErrorContext());

            Assert.Contains("System.InvalidOperationException: outer", report);
            Assert.Contains("caused by: System.NullReferenceException: inner", report);
        }

        [Fact]
        public void MissingData_DoesNotCrashTheReport()
        {
            string report = ErrorReport.Build(null, null);

            Assert.Contains("(no exception object)", report);
            Assert.Contains("(none)", report);
        }

        [Fact]
        public void FirstOwnFrame_SkipsGameFrames()
        {
            string stack =
                "  at InteractablePackagingBox_Item.DispenseItem (System.Boolean isPlayer, ShelfCompartment target) [0x00012] in <abc>:0\n" +
                "  at SmartShelfFill.Game.GameBox.PutOneItemInto (SmartShelfFill.Core.IShelfSlot slot) [0x00000] in <def>:0\n" +
                "  at SmartShelfFill.Core.SalesSlotFiller.FillFromOneBox (SmartShelfFill.Core.IShelfSlot slot) [0x00040] in <def>:0";

            Assert.Equal("SmartShelfFill.Game.GameBox.PutOneItemInto (SmartShelfFill.Core.IShelfSlot slot) [0x00000] in <def>:0",
                ErrorReport.FirstOwnFrame(stack));
        }

        [Fact]
        public void FirstOwnFrame_WithoutOwnCode_IsNull()
        {
            Assert.Null(ErrorReport.FirstOwnFrame(null));
            Assert.Null(ErrorReport.FirstOwnFrame(""));
            Assert.Null(ErrorReport.FirstOwnFrame("  at UnityEngine.Object.Destroy () [0x0] in <x>:0"));
        }
    }

    public static class ThrowingHelper
    {
        public static void Fail()
        {
            throw new InvalidOperationException("test error from the mod");
        }
    }

    /// <summary>Crash detection through the run marker (RunMarker).</summary>
    public class RunMarkerTests
    {
        [Fact]
        public void NormalRun_LeavesNoTrace()
        {
            var store = new InMemoryMarkerStore();
            var marker = new RunMarker(store);

            marker.Begin(3, "Fill on storage slot #2", DateTime.Now);
            marker.End();

            Assert.Null(store.Content);
            Assert.Null(new RunMarker(store).CheckPreviousSession());
        }

        [Fact]
        public void CrashDuringRun_IsReportedOnNextStart_ExactlyOnce()
        {
            var store = new InMemoryMarkerStore();
            new RunMarker(store).Begin(5, "Fill on sales slot #0", new DateTime(2026, 12, 1, 1, 14, 0));
            // ... the game crashes, End() is never called ...

            var afterRestart = new RunMarker(store);
            string note = afterRestart.CheckPreviousSession();

            Assert.NotNull(note);
            Assert.Contains("Run #5", note);
            Assert.Contains("sales slot #0", note);
            Assert.Contains("2026-12-01 01:14:00", note);
            Assert.Null(afterRestart.CheckPreviousSession());
        }

        [Fact]
        public void BrokenStorage_NeverThrowsIntoTheGame()
        {
            var marker = new RunMarker(new InMemoryMarkerStore { Broken = true });

            Exception error = Record.Exception(() =>
            {
                marker.Begin(1, "x", DateTime.Now);
                marker.End();
                marker.CheckPreviousSession();
            });

            Assert.Null(error);
            Assert.Contains("IOException", marker.LastProblem);
        }

        [Fact]
        public void FileMarkerStore_RoundTrip()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ssf-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new FileMarkerStore(Path.Combine(folder, "sub", "run-in-progress.txt"));

                Assert.Null(store.ReadAndDelete());
                store.Write("Run #9 - non-ASCII text: \u00e4\u00f6\u00fc");
                Assert.True(File.Exists(store.FilePath));
                Assert.Equal("Run #9 - non-ASCII text: \u00e4\u00f6\u00fc", store.ReadAndDelete());
                Assert.False(File.Exists(store.FilePath));
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }
    }

    /// <summary>The mod's own log file (RotatingFileLog).</summary>
    public class RotatingFileLogTests
    {
        [Fact]
        public void WritesLines_AndCreatesMissingFolders()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ssf-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var log = new RotatingFileLog(Path.Combine(folder, "a", "b", "mod.log"));
                log.Append("first line");
                log.Append("second line - \u00e4\u00f6\u00fc");

                string[] lines = File.ReadAllLines(log.FilePath);
                Assert.Equal(new[] { "first line", "second line - \u00e4\u00f6\u00fc" }, lines);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void TooBigFile_IsRotatedToOld()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ssf-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var log = new RotatingFileLog(Path.Combine(folder, "mod.log"), maxBytes: 200);
                for (int i = 0; i < 10; i++)
                    log.Append(new string((char)('a' + i), 50));

                Assert.True(File.Exists(log.OldFilePath));
                Assert.True(new FileInfo(log.FilePath).Length < 200 + 60);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void UnwritablePath_NeverThrowsIntoTheGame()
        {
            string blocker = Path.Combine(Path.GetTempPath(), "ssf-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(blocker, "I am a file, not a folder");
            try
            {
                var log = new RotatingFileLog(Path.Combine(blocker, "sub", "mod.log"));

                Exception error = Record.Exception(() => log.Append("line"));

                Assert.Null(error);
                Assert.NotNull(log.LastProblem);
            }
            finally
            {
                File.Delete(blocker);
            }
        }
    }

    /// <summary>Game version check.</summary>
    public class GameVersionCheckTests
    {
        [Fact]
        public void Sha256_MatchesKnownValue()
        {
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
                GameVersionCheck.Sha256Hex(System.Text.Encoding.ASCII.GetBytes("abc")));
        }

        [Theory]
        [InlineData("1.07", "ABC", VersionMatch.Match)]
        [InlineData("1.07", "def", VersionMatch.DifferentFile)]
        [InlineData("1.08", "def", VersionMatch.DifferentVersion)]
        [InlineData("1.08", "abc", VersionMatch.Match)]
        [InlineData("", "abc", VersionMatch.Unknown)]
        [InlineData("1.07", "", VersionMatch.Unknown)]
        public void Compare_RecognisesAllCases(string actualVersion, string actualHash, VersionMatch expected)
        {
            Assert.Equal(expected, GameVersionCheck.Compare("1.07", "abc", actualVersion, actualHash));
        }

        [Fact]
        public void Describe_NamesBothVersions_WhenTheyDiffer()
        {
            string text = GameVersionCheck.Describe(VersionMatch.DifferentVersion, "1.07", "1.08", "0123456789abcdef");
            Assert.Contains("1.07", text);
            Assert.Contains("1.08", text);
            Assert.Contains("WARNING", text);
        }
    }

#pragma warning disable CS0169, CS0649, CS0414 // fields are only looked up via reflection
    public class DummyBase
    {
        private bool m_IsBeingHold;

        protected void BaseOnly(int value)
        {
        }
    }

    public class DummyGameClass : DummyBase
    {
        private static DummyGameClass m_Instance;
        private int m_ReservedSlotCount;

        public void DispenseItem(bool isPlayer, string target)
        {
        }

        private void Secret()
        {
        }

        public static int StaticMethod() => 1;
    }
#pragma warning restore CS0169, CS0649, CS0414

    /// <summary>Self-test: do the game members still exist? (ApiRequirementCheck)</summary>
    public class ApiRequirementCheckTests
    {
        [Fact]
        public void ExistingMembers_AreFound()
        {
            Assert.True(ApiRequirementCheck.Exists(ApiRequirement.Method(typeof(DummyGameClass), "DispenseItem", typeof(bool), typeof(string))));
            Assert.True(ApiRequirementCheck.Exists(ApiRequirement.Method(typeof(DummyGameClass), "Secret")));
            Assert.True(ApiRequirementCheck.Exists(ApiRequirement.Method(typeof(DummyGameClass), "StaticMethod")));
            Assert.True(ApiRequirementCheck.Exists(ApiRequirement.Method(typeof(DummyGameClass), "BaseOnly", typeof(int))));
            Assert.True(ApiRequirementCheck.Exists(ApiRequirement.Field(typeof(DummyGameClass), "m_ReservedSlotCount", typeof(int))));
            Assert.True(ApiRequirementCheck.Exists(ApiRequirement.Field(typeof(DummyGameClass), "m_IsBeingHold", typeof(bool))));
            Assert.True(ApiRequirementCheck.Exists(ApiRequirement.Field(typeof(DummyGameClass), "m_Instance", typeof(DummyGameClass), isStatic: true)));
        }

        [Fact]
        public void ChangedOrMissingMembers_AreReported()
        {
            Assert.False(ApiRequirementCheck.Exists(ApiRequirement.Method(typeof(DummyGameClass), "DispenseItem", typeof(bool))));
            Assert.False(ApiRequirementCheck.Exists(ApiRequirement.Method(typeof(DummyGameClass), "DoesNotExist")));
            Assert.False(ApiRequirementCheck.Exists(ApiRequirement.Field(typeof(DummyGameClass), "m_ReservedSlotCount", typeof(string))));
            Assert.False(ApiRequirementCheck.Exists(ApiRequirement.Field(typeof(DummyGameClass), "m_Instance", typeof(DummyGameClass), isStatic: false)));
            Assert.False(ApiRequirementCheck.Exists(ApiRequirement.Method(null, "DispenseItem")));
            Assert.False(ApiRequirementCheck.Exists(null));
        }

        [Fact]
        public void FindMissing_ListsReadableNames()
        {
            var missing = ApiRequirementCheck.FindMissing(new[]
            {
                ApiRequirement.Method(typeof(DummyGameClass), "DispenseItem", typeof(bool), typeof(string)),
                ApiRequirement.Method(typeof(DummyGameClass), "DoesNotExist", typeof(int)),
                ApiRequirement.Field(typeof(DummyGameClass), "m_Missing", typeof(bool))
            });

            Assert.Equal(2, missing.Count);
            Assert.Equal("DummyGameClass.DoesNotExist(Int32)", missing[0]);
            Assert.Equal("DummyGameClass.m_Missing (field of type Boolean)", missing[1]);
        }

        [Fact]
        public void NoRequirements_NothingMissing()
        {
            Assert.Empty(ApiRequirementCheck.FindMissing(null));
        }
    }
}
