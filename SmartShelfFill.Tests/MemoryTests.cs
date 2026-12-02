using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SmartShelfFill.Core;
using Xunit;

namespace SmartShelfFill.Tests
{
    /// <summary>
    /// Memory safety: nothing may accumulate over the play time.
    ///  - After a run the logic holds no game objects (otherwise destroyed boxes would stay in memory).
    ///  - Everything that lives longer (journal, log file) has a fixed upper limit.
    ///  - The core has no mutable static fields (a classic cause of memory leaks in mods).
    /// </summary>
    public class MemoryTests
    {
        [Fact]
        public void AfterARun_NoBoxOrSlotIsKeptAlive()
        {
            var journal = new RunJournal();
            var action = new ShelfAction(new FakeBin { KeepReferences = false }, journal);

            List<WeakReference> references = RunOnceAndForgetEverything(action);
            ForceFullGarbageCollection();

            Assert.All(references, reference => Assert.False(reference.IsAlive, "A game object is still held after the run."));
            GC.KeepAlive(action);
            GC.KeepAlive(journal);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<WeakReference> RunOnceAndForgetEverything(ShelfAction action)
        {
            var slot = FakeSlot.Sales(capacity: 10);
            var boxes = new List<FakeBox> { FakeBox.Closed(items: 8, distance: 1), FakeBox.Closed(items: 8, distance: 2) };

            action.Run(slot, boxes, Make.Origin, Make.Settings());

            var references = new List<WeakReference> { new WeakReference(slot) };
            references.AddRange(boxes.Select(box => new WeakReference(box)));
            return references;
        }

        [Fact]
        public void RestockAll_KeepsNoBoxBetweenSteps()
        {
            // Restock all runs over several frames. Boxes come in fresh on every step and must not be kept.
            RestockAllRun run = NewRestockAllRun();
            List<WeakReference> boxes = StepOnceAndForgetTheBoxes(run);
            ForceFullGarbageCollection();

            Assert.All(boxes, reference => Assert.False(reference.IsAlive, "Restock all keeps a box between two frames."));
            GC.KeepAlive(run);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static RestockAllRun NewRestockAllRun()
        {
            var slots = new[] { FakeSlot.Sales(capacity: 4), FakeSlot.Sales(capacity: 4) };
            return new RestockAllRun(slots, Make.Settings(), new FakeBin { KeepReferences = false }, new RunJournal());
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<WeakReference> StepOnceAndForgetTheBoxes(RestockAllRun run)
        {
            var boxes = new List<FakeBox> { FakeBox.Closed(items: 8, distance: 1), FakeBox.Closed(items: 8, distance: 2) };
            run.Step(boxes);
            return boxes.Select(box => new WeakReference(box)).ToList();
        }

        private static void ForceFullGarbageCollection()
        {
            for (int i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        [Fact]
        public void Journal_StaysBounded_EvenAfterHugeAmountsOfSteps()
        {
            var journal = new RunJournal(capacity: 64);

            for (int i = 0; i < 100_000; i++)
                journal.Add($"Step {i}");

            Assert.Equal(64, journal.Count);
            IReadOnlyList<string> steps = journal.Snapshot();
            Assert.EndsWith("Step 99999", steps[steps.Count - 1]);
            Assert.EndsWith("Step 99936", steps[0]);
        }

        [Fact]
        public void ManyRuns_WithTheSameJournal_DoNotGrowIt()
        {
            var journal = new RunJournal();
            var action = new ShelfAction(new FakeBin { KeepReferences = false }, journal);

            for (int run = 0; run < 5_000; run++)
                action.Run(FakeSlot.Sales(capacity: 4), new[] { FakeBox.Closed(items: 8) }, Make.Origin, Make.Settings());

            Assert.True(journal.Count <= journal.Capacity);
        }

        [Fact]
        public void Core_HasNoMutableStaticFields()
        {
            Assembly core = typeof(ShelfAction).Assembly;
            var offenders = new List<string>();

            foreach (Type type in core.GetTypes())
            {
                if (type.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.Name.Contains("<"))
                    continue; // compiler-generated helper classes (e.g. for lambdas)

                foreach (FieldInfo staticField in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (staticField.IsLiteral || staticField.IsInitOnly || staticField.IsDefined(typeof(CompilerGeneratedAttribute), false))
                        continue;
                    offenders.Add($"{type.FullName}.{staticField.Name}");
                }
            }

            Assert.True(offenders.Count == 0, "Mutable static fields in the core: " + string.Join(", ", offenders));
        }

        [Fact]
        public void LogFile_NeverGrowsBeyondTwoFiles()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ssf-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = Path.Combine(folder, "test.log");
                var log = new RotatingFileLog(path, maxBytes: 10_000);
                string line = new string('x', 100);

                for (int i = 0; i < 2_000; i++)
                    log.Append(line);

                string[] files = Directory.GetFiles(folder);
                Assert.Equal(2, files.Length);
                Assert.True(new FileInfo(path).Length <= 10_000 + 200);
                Assert.True(new FileInfo(path + ".old").Length <= 10_000 + 200);
                Assert.Null(log.LastProblem);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }
    }
}
