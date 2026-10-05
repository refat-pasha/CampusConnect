namespace CampusConnect.Web.ViewModels;

/// <summary>Shared empty-state content so every list screen explains what to do next.</summary>
public class EmptyStateViewModel(string title, string message)
{
    public string Title { get; } = title;

    public string Message { get; } = message;
}