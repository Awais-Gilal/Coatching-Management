namespace CoatchingManagement.Services;

public sealed class AlertItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Message { get; set; } = string.Empty;
    public string ThemeClass { get; set; } = "alert-warning"; // alert-warning, alert-success, alert-danger, alert-info
}

public sealed class AlertService
{
    public event Action? OnChange;
    public event Action? OnProfileUpdated;

    public List<AlertItem> Alerts { get; } = new();

    public void Show(string message, string themeClass = "alert-warning", int durationMs = 5000)
    {
        var alert = new AlertItem
        {
            Message = message,
            ThemeClass = themeClass
        };

        Alerts.Add(alert);
        OnChange?.Invoke();

        _ = AutoDisposeAsync(alert.Id, durationMs);
    }

    private async Task AutoDisposeAsync(Guid id, int durationMs)
    {
        await Task.Delay(durationMs);
        Remove(id);
    }

    public void Remove(Guid id)
    {
        var item = Alerts.FirstOrDefault(x => x.Id == id);
        if (item is not null)
        {
            Alerts.Remove(item);
            OnChange?.Invoke();
        }
    }

    public void NotifyProfileUpdated()
    {
        OnProfileUpdated?.Invoke();
    }
}