using TeamNest.Helpers;

namespace TeamNest.Services;

public record RecentProject(int Id, string Name);

/// <summary>
/// Remembers the last few project boards this browser opened, using Session.
/// Session data lives on the server and is linked to the browser by a cookie,
/// so it's per visit: it's cleared when the user logs out or after 30 minutes of inactivity.
/// </summary>
public interface IRecentProjectsService
{
    IReadOnlyList<RecentProject> GetAll();
    void Add(int projectId, string name);
    void Remove(int projectId);
}

public class RecentProjectsService : IRecentProjectsService
{
    private const string SessionKey = "RecentProjects";
    private const int MaxItems = 5;

    private readonly IHttpContextAccessor _httpContextAccessor;

    public RecentProjectsService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ISession Session =>
        _httpContextAccessor.HttpContext?.Session
        ?? throw new InvalidOperationException("Session is not available.");

    public IReadOnlyList<RecentProject> GetAll() =>
        Session.GetObject<List<RecentProject>>(SessionKey) ?? new List<RecentProject>();

    public void Add(int projectId, string name)
    {
        // Newest first, no duplicates, at most 5
        var list = GetAll().Where(p => p.Id != projectId).ToList();
        list.Insert(0, new RecentProject(projectId, name));
        Session.SetObject(SessionKey, list.Take(MaxItems).ToList());
    }

    public void Remove(int projectId)
    {
        var list = GetAll().Where(p => p.Id != projectId).ToList();
        Session.SetObject(SessionKey, list);
    }
}
