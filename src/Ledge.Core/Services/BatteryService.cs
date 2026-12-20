namespace Ledge.Core.Services;

using System;
using System.Runtime.InteropServices;
using System.Threading;

public sealed record BatteryInfo(
    bool HasBattery,
    bool IsCharging,
    int Percent,
    string StatusSummary
);

public interface IBatteryService : IDisposable
{
    BatteryInfo Current { get; }
    event Action<BatteryInfo>? BatteryChanged;
    event Action<string, int>? BatteryAlertTriggered; // (AlertTitle, percent)
    void Refresh();
}

public sealed class BatteryService : IBatteryService
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    private readonly Timer _pollTimer;
    private BatteryInfo _lastInfo;
    private bool _lowBatteryAlertFired;
    private bool _isDisposed;

    public BatteryInfo Current => _lastInfo;

    public event Action<BatteryInfo>? BatteryChanged;
    public event Action<string, int>? BatteryAlertTriggered;

    public BatteryService(int pollIntervalMs = 5000)
    {
        _lastInfo = QueryPowerStatus();
        _pollTimer = new Timer(OnPoll, null, pollIntervalMs, pollIntervalMs);
    }

    private void OnPoll(object? state)
    {
        if (_isDisposed) return;
        Refresh();
    }

    public void Refresh()
    {
        var newInfo = QueryPowerStatus();
        bool changed = newInfo != _lastInfo;

        if (changed)
        {
            // Check for AC power connection/disconnection transitions
            if (newInfo.HasBattery)
            {
                if (newInfo.IsCharging && !_lastInfo.IsCharging)
                {
                    BatteryAlertTriggered?.Invoke("⚡ Power Connected", newInfo.Percent);
                }
                else if (!newInfo.IsCharging && _lastInfo.IsCharging)
                {
                    BatteryAlertTriggered?.Invoke("🔋 On Battery Power", newInfo.Percent);
                }

                // Low battery alert (below 20%)
                if (!newInfo.IsCharging && newInfo.Percent <= 20 && !_lowBatteryAlertFired)
                {
                    _lowBatteryAlertFired = true;
                    BatteryAlertTriggered?.Invoke("🪫 Low Battery Alert", newInfo.Percent);
                }
                else if (newInfo.Percent > 25 || newInfo.IsCharging)
                {
                    _lowBatteryAlertFired = false;
                }
            }

            _lastInfo = newInfo;
            BatteryChanged?.Invoke(newInfo);
        }
    }

    private static BatteryInfo QueryPowerStatus()
    {
        try
        {
            if (GetSystemPowerStatus(out var status))
            {
                bool hasBattery = status.BatteryFlag != 128 && status.BatteryLifePercent <= 100;
                if (!hasBattery)
                {
                    return new BatteryInfo(false, false, 100, "Desktop AC Power");
                }

                bool isCharging = status.ACLineStatus == 1 || (status.BatteryFlag & 8) != 0;
                int percent = Math.Clamp((int)status.BatteryLifePercent, 0, 100);
                string summary = isCharging ? $"Charging ({percent}%)" : $"{percent}% Remaining";

                return new BatteryInfo(true, isCharging, percent, summary);
            }
        }
        catch
        {
        }

        return new BatteryInfo(false, false, 100, "Unknown Power State");
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _pollTimer.Dispose();
    }
}
