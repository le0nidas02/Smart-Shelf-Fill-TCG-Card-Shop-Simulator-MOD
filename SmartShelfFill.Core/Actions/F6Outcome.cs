namespace SmartShelfFill.Core
{
    /// <summary>Result of one fill action: what happened and which hint the game should show.</summary>
    public sealed class F6Outcome
    {
        /// <summary>Kind of built-in game hint (<see cref="Hint.None"/> = none). Fallback if the own text cannot be shown.</summary>
        public Hint Hint { get; internal set; } = Hint.None;

        /// <summary>Own message for the player (English, one line, <see cref="PlayerMessages"/>); null = none.</summary>
        public string PlayerMessage { get; internal set; }

        /// <summary>One readable line for the log.</summary>
        public string Summary { get; internal set; } = "";

        /// <summary>
        /// true = safety stop (SPEC L1): the game did not carry out a step, or a hard limit was reached.
        /// The action is never retried.
        /// </summary>
        public bool Aborted { get; internal set; }

        /// <summary>Reason for the stop (only if <see cref="Aborted"/>).</summary>
        public string AbortReason { get; internal set; }

        public int ItemsMoved { get; internal set; }

        public int BoxesUsed { get; internal set; }

        public int BoxesStored { get; internal set; }

        public int BoxesDisposed { get; internal set; }

        /// <summary>How often game methods were called (open, put item, store box).</summary>
        public int GameCalls { get; internal set; }

        internal static F6Outcome Skipped(Hint hint, string summary, string playerMessage = null)
        {
            return new F6Outcome { Hint = hint, Summary = summary, PlayerMessage = playerMessage };
        }

        internal void Abort(string reason, RunJournal journal)
        {
            Aborted = true;
            AbortReason = reason;
            PlayerMessage = PlayerMessages.Stopped;
            journal?.Add("ABORT: " + reason);
        }
    }
}
