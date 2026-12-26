using System;

namespace Pcoffee
{
    // Pure timer window rules shared by tray transitions and tests.
    internal static class TimerRules
    {
        public static bool IsActive(DateTime value)
        {
            return value != DateTime.MinValue;
        }

        public static bool IsDue(DateTime value, DateTime now)
        {
            return IsActive(value) && now >= value;
        }

        // Setting a timer keeps existing timers only when their windows do not overlap the new one.
        public static bool KeepSleepAfterHold(DateTime sleepAt, DateTime holdUntil)
        {
            return !IsActive(sleepAt) || sleepAt > holdUntil;
        }

        public static bool KeepWakeAfterHold(DateTime wakeAt, DateTime holdUntil)
        {
            return !IsActive(wakeAt) || wakeAt < holdUntil;
        }

        public static bool KeepHoldAfterSleep(DateTime holdUntil, DateTime sleepAt)
        {
            return IsActive(holdUntil) && sleepAt > holdUntil;
        }

        public static bool KeepWakeAfterSleep(DateTime wakeAt, DateTime sleepAt)
        {
            return !IsActive(wakeAt) || wakeAt >= sleepAt;
        }

        public static bool KeepHoldAfterWake(DateTime holdUntil, DateTime wakeAt)
        {
            return IsActive(holdUntil) && holdUntil > wakeAt;
        }

        public static bool KeepSleepAfterWake(DateTime sleepAt, DateTime wakeAt)
        {
            return !IsActive(sleepAt) || sleepAt < wakeAt;
        }
    }
}
