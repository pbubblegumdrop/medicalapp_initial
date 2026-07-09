namespace medicalapp.Models.ViewModels;

public class EmptyStateViewModel
{
    public string Message { get; set; } = "No items found.";
    public string? SubMessage { get; set; }
    public string? IconClass { get; set; }
    public string? LinkUrl { get; set; }
    public string? LinkText { get; set; }
}

public class StatCardViewModel
{
    public string IconClass { get; set; } = "fas fa-chart-bar";
    public object Number { get; set; } = 0;
    public string Label { get; set; } = string.Empty;
}
