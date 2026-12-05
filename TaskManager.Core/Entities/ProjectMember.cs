using TaskManager.Core.Enums;

namespace TaskManager.Core.Entities
{
    public class ProjectMember
    {
        public Guid ProjectId { get; set; }
        public Project Project { get; set; } = null!;

        public string UserId { get; set; } = null!;
        public AppUser AppUser { get; set; } = null!;

        public ProjectRole Role { get; set; }
    }
}