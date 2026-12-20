namespace Ledge.Core.Abstractions;

public interface IClockService : IDisposable
{
    event EventHandler<DateTime>? TimeChanged;
    DateTime Now { get; }
    string FormatTime(string format = "t");
    string FormatDate(string format = "D");
}
