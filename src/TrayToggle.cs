namespace Pcoffee
{
    internal enum TrayToggleAction
    {
        ReleaseLocal,
        LockedNoOp,
        TurnOnManual
    }

    internal static class TrayToggle
    {
        public static TrayToggleAction Decide(bool awake, bool hasLocalTimers, bool leaseActive)
        {
            if (awake || hasLocalTimers) return TrayToggleAction.ReleaseLocal;
            if (leaseActive) return TrayToggleAction.LockedNoOp;
            return TrayToggleAction.TurnOnManual;
        }
    }
}
