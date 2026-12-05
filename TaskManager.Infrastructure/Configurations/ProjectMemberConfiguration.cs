using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManager.Core.Entities;

namespace TaskManager.Infrastructure.Configurations;

public class ProjectMemberConfiguration : IEntityTypeConfiguration<ProjectMember>
{
    public void Configure(EntityTypeBuilder<ProjectMember> builder)
    {
        builder.HasKey(k => new { k.UserId, k.ProjectId });

        builder.Property(p => p.Role)
            .HasConversion<string>()
            .IsRequired();

        builder.HasOne(p => p.AppUser)
            .WithMany(p => p.ProjectMembers)
            .HasForeignKey(p => p.UserId);

        builder.HasOne(p => p.Project)
            .WithMany(p => p.ProjectMembers)
            .HasForeignKey(p => p.ProjectId);
    }
}