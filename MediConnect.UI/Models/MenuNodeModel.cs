namespace MediConnect.UI.Models;

/// <summary>
/// Model for the recursive _MenuNode partial. The sidebar model is passed down
/// so nested items can share the active-route calculation.
/// </summary>
public class MenuNodeModel
{
    public UserMenuVM Menu { get; set; } = new();

    public SidebarMenuModel Sidebar { get; set; } = new();

    public int Depth { get; set; }
}
