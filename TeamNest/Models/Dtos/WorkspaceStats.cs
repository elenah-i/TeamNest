namespace TeamNest.Models.Dtos;

public class WorkspaceStats
{
    public int TotalProjects { get; set; }
    public int ActiveProjects { get; set; }
    public int OpenTasks { get; set; }
    public int DoneTasks { get; set; }
    public int MemberCount { get; set; }
}
