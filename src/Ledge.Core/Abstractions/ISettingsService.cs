using Ledge.Core.Models;

namespace Ledge.Core.Abstractions;

public interface ISettingsService
{
    AppSettings Current { get; }
    event Action<AppSettings, string>? SettingChanged;
    void Update(Action<AppSettings> updateAction);
    Task SaveAsync();
    void Reload();
}
