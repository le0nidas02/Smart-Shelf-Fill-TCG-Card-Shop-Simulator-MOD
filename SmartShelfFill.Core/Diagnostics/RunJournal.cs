using System;
using System.Collections.Generic;
using System.Globalization;

namespace SmartShelfFill.Core
{
    /// <summary>
    /// Remembers the last steps of a run ("breadcrumbs") for error reports.
    ///
    /// Memory safety:
    ///  - fixed capacity: when it is reached, the oldest entry is dropped, so the journal can never grow without bound.
    ///  - stores text only, never game objects, so destroyed objects are not kept alive.
    /// </summary>
    public sealed class RunJournal
    {
        public const int DefaultCapacity = 64;

        private readonly Queue<string> entries;
        private readonly Func<DateTime> clock;

        public RunJournal(int capacity = DefaultCapacity, Func<DateTime> clock = null)
        {
            if (capacity < 1)
                throw new ArgumentOutOfRangeException(nameof(capacity), "The journal needs room for at least one entry.");

            Capacity = capacity;
            entries = new Queue<string>(capacity);
            this.clock = clock ?? (() => DateTime.Now);
        }

        public int Capacity { get; }

        public int Count => entries.Count;

        public void Add(string step)
        {
            while (entries.Count >= Capacity)
                entries.Dequeue();

            entries.Enqueue(clock().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + step);
        }

        public void Clear() => entries.Clear();

        /// <summary>Copy of the current entries, oldest first.</summary>
        public IReadOnlyList<string> Snapshot() => entries.ToArray();
    }
}
