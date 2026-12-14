using Microsoft.EntityFrameworkCore;
using TaskManager.Core.DTOs;
using TaskManager.Core.DTOs.Task;
using TaskManager.Core.Entities;
using TaskManager.Core.Exceptions;
using TaskManager.Core.Interfaces;
using TaskManager.Infrastructure.Data;
using TaskManager.Core.Enums;

namespace TaskManager.Infrastructure.Services;

public class TaskItemService(AppDbContext context) : ITaskItemService
{
    private readonly AppDbContext _context = context;
    public async Task<PageResult<TaskItemDto>> GetAllTasksAsync(string userId, Guid workspaceId, Guid projectId, TaskQueryParamsDto queryDto)
    {
        var workspaceMember = await GetWorkspaceMemberAsync(userId, workspaceId)
            ?? throw new AppException("You are not a member of this workspace", 403);

        var project = await GetProjectAsync(workspaceId, projectId)
            ?? throw new AppException("Project doesn't exist", 404);

        var projectMember = await GetProjectMemberAsync(userId, projectId);

        var isWorkspaceManager = workspaceMember.Role == WorkspaceRole.WorkspaceOwner || workspaceMember.Role == WorkspaceRole.WorkspaceManager;

        var isProjectManager = projectMember?.Role == ProjectRole.ProjectManager;

        if (!isWorkspaceManager && projectMember == null)
            throw new AppException("You are not a member of this project!", 403);

        var query = _context.TaskItems.Where(q => q.ProjectId == projectId);

        if (!isWorkspaceManager && !isProjectManager)
            query = query.Where(t => t.AssignedToId == userId);

        if (queryDto.Status != null)
            query = query.Where(q => q.Status == queryDto.Status);

        if (queryDto.Priority != null)
            query = query.Where(q => q.Priority == queryDto.Priority);

        if (queryDto.DeadlineBefore != null)
            query = query.Where(q => q.Deadline <= queryDto.DeadlineBefore);

        if (queryDto.AssignedToId != null)
            query = query.Where(q => q.AssignedToId == queryDto.AssignedToId);

        if (queryDto.PageSize > 50) queryDto.PageSize = 50;
        if (queryDto.PageSize < 1) queryDto.PageSize = 1;
        if (queryDto.Page < 1) queryDto.Page = 1;

        var totalCount = await query.CountAsync();

        var tasks = await query
            .Skip((queryDto.Page - 1) * queryDto.PageSize)
            .Take(queryDto.PageSize)
            .Select(t => new TaskItemDto
            {
                Id = t.Id,
                ProjectId = t.ProjectId,
                CreatorId = t.CreatorId,
                AssignedToId = t.AssignedToId,
                Title = t.Title,
                Description = t.Description,
                Status = t.Status,
                Priority = t.Priority,
                Deadline = t.Deadline,
                CreatedAt = t.CreatedAt,
            })
            .ToListAsync();

        return new PageResult<TaskItemDto>
        {
            Items = tasks,
            Page = queryDto.Page,
            PageSize = queryDto.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<TaskItemDto> GetTaskByIdAsync(string userId, Guid workspaceId, Guid projectId, Guid taskId)
    {
        var workspaceMember = await GetWorkspaceMemberAsync(userId, workspaceId)
           ?? throw new AppException("You are not a member of this workspace", 403);

        var project = await GetProjectAsync(workspaceId, projectId)
            ?? throw new AppException("Project doesn't exist", 404);

        var projectMember = await GetProjectMemberAsync(userId, projectId);

        var isWorkspaceManager = workspaceMember.Role == WorkspaceRole.WorkspaceOwner || workspaceMember.Role == WorkspaceRole.WorkspaceManager;

        var isProjectManager = projectMember?.Role == ProjectRole.ProjectManager;

        if (!isWorkspaceManager && projectMember == null)
            throw new AppException("You are not a member of this project!", 403);

        TaskItem task;

        if (isWorkspaceManager || isProjectManager)
        {
            task = await GetTaskAsync(projectId, taskId)
                ?? throw new AppException("Task does not exist", 404);
        }
        else
        {
            task = await _context.TaskItems
                .FirstOrDefaultAsync(t =>
                    t.Id == taskId &&
                    t.AssignedToId == userId &&
                    t.ProjectId == projectId)
                ?? throw new AppException("Task does not exist", 404);
        }

        return new TaskItemDto
        {
            Id = task.Id,
            ProjectId = task.ProjectId,
            CreatorId = task.CreatorId,
            AssignedToId = task.AssignedToId,
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            Priority = task.Priority,
            Deadline = task.Deadline,
            CreatedAt = task.CreatedAt,
        };
    }

    public async Task<TaskItemDto> CreateTaskAsync(string userId, Guid workspaceId, Guid projectId, CreateTaskItemDto dto)
    {
        var workspaceMember = await GetWorkspaceMemberAsync(userId, workspaceId)
            ?? throw new AppException("You are not a member of this workspace!", 403);

        var project = await GetProjectAsync(workspaceId, projectId)
            ?? throw new AppException("Project not found!", 404);

        var projectMember = await GetProjectMemberAsync(userId, projectId);

        var isWorkspaceOwner = workspaceMember.Role == WorkspaceRole.WorkspaceOwner;

        var isProjectManager = projectMember?.Role == ProjectRole.ProjectManager;

        if (!isWorkspaceOwner && !isProjectManager)
            throw new AppException("You are not Authorized to create a task!", 403);

        if (string.IsNullOrWhiteSpace(dto.AssignedToId))
            throw new AppException("No assignee was selected!", 400);

        var assignedToTaskExist = await _context.ProjectMembers.AnyAsync(p => p.UserId == dto.AssignedToId && p.ProjectId == projectId);

        if (!assignedToTaskExist)
            throw new AppException("No member with this Id was found in Project!", 404);

        var newTask = new TaskItem
        {
            ProjectId = projectId,
            CreatorId = userId,
            AssignedToId = dto.AssignedToId,
            Title = dto.Title,
            Description = dto.Description,
            Priority = dto.Priority,
            Deadline = dto.Deadline,
        };

        _context.TaskItems.Add(newTask);
        await _context.SaveChangesAsync();

        return new TaskItemDto
        {
            Id = newTask.Id,
            ProjectId = newTask.ProjectId,
            CreatorId = newTask.CreatorId,
            AssignedToId = newTask.AssignedToId,
            Title = newTask.Title,
            Description = newTask.Description,
            Status = newTask.Status,
            Priority = newTask.Priority,
            Deadline = newTask.Deadline,
            CreatedAt = newTask.CreatedAt,
        };
    }

    public async Task<TaskItemDto> UpdateTaskAsync(string userId, Guid workspaceId, Guid projectId, Guid taskId, UpdateTaskItemDto dto)
    {
        var workspaceMember = await GetWorkspaceMemberAsync(userId, workspaceId)
            ?? throw new AppException("You are not a member of this workspace!", 403);

        var project = await GetProjectAsync(workspaceId, projectId)
            ?? throw new AppException("Project not found!", 404);

        var projectMember = await GetProjectMemberAsync(userId, projectId);

        var isWorkspaceOwner = workspaceMember.Role == WorkspaceRole.WorkspaceOwner;

        var isProjectManager = projectMember?.Role == ProjectRole.ProjectManager;

        if (!isWorkspaceOwner && !isProjectManager)
            throw new AppException("You are not Authorized to update a task!", 403);

        var task = await GetTaskAsync(projectId, taskId)
            ?? throw new AppException("Task does not exist", 404);

        task.Title = dto.Title ?? task.Title;
        task.Description = dto.Description ?? task.Description;
        task.Deadline = dto.Deadline ?? task.Deadline;
        task.Priority = dto.Priority ?? task.Priority;

        await _context.SaveChangesAsync();

        return new TaskItemDto
        {
            Id = task.Id,
            ProjectId = task.ProjectId,
            CreatorId = task.CreatorId,
            AssignedToId = task.AssignedToId,
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            Priority = task.Priority,
            Deadline = task.Deadline,
            CreatedAt = task.CreatedAt,
        };
    }

    public async Task<TaskItemDto> UpdateTaskStatusAsync(string userId, Guid workspaceId, Guid projectId, Guid taskId, UpdateTaskItemStatusDto dto)
    {
        var workspaceMember = await GetWorkspaceMemberAsync(userId, workspaceId)
            ?? throw new AppException("You are not a member of this workspace!", 403);

        var project = await GetProjectAsync(workspaceId, projectId)
            ?? throw new AppException("Project not found!", 404);

        var projectMember = await GetProjectMemberAsync(userId, projectId);

        var isWorkspaceOwner = workspaceMember.Role == WorkspaceRole.WorkspaceOwner;

        var isProjectManager = projectMember?.Role == ProjectRole.ProjectManager;

        var isAssignedTo = await _context.TaskItems.AnyAsync(t => t.ProjectId == projectId && t.Id == taskId && t.AssignedToId == userId);

        var task = await GetTaskAsync(projectId, taskId)
            ?? throw new AppException("Task does not exist", 404);

        if (!isWorkspaceOwner && !isProjectManager && !isAssignedTo)
            throw new AppException("You are not Authorized to update a task status!", 403);

        task.Status = dto.Status;

        await _context.SaveChangesAsync();

        return new TaskItemDto
        {
            Id = task.Id,
            ProjectId = task.ProjectId,
            CreatorId = task.CreatorId,
            AssignedToId = task.AssignedToId,
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            Priority = task.Priority,
            Deadline = task.Deadline,
            CreatedAt = task.CreatedAt,
        };
    }

    public async Task RemoveTaskAsync(string userId, Guid workspaceId, Guid projectId, Guid taskId)
    {
        var workspaceMember = await GetWorkspaceMemberAsync(userId, workspaceId)
             ?? throw new AppException("You are not a member of this workspace!", 403);

        var project = await GetProjectAsync(workspaceId, projectId)
            ?? throw new AppException("Project not found!", 404);

        var projectMember = await GetProjectMemberAsync(userId, projectId);

        var isWorkspaceOwner = workspaceMember.Role == WorkspaceRole.WorkspaceOwner;

        var isProjectManager = projectMember?.Role == ProjectRole.ProjectManager;

        var task = await GetTaskAsync(projectId, taskId)
            ?? throw new AppException("Task does not exist", 404);

        if (!isWorkspaceOwner && !isProjectManager)
            throw new AppException("You are not Authorized to delete a task!", 403);

        task.IsDeleted = true;
        await _context.SaveChangesAsync();
    }

    public async Task RestoreTaskAsync(string userId, Guid workspaceId, Guid projectId, Guid taskId)
    {
        var workspaceMember = await GetWorkspaceMemberAsync(userId, workspaceId)
             ?? throw new AppException("You are not a member of this workspace!", 403);

        var project = await GetProjectAsync(workspaceId, projectId)
            ?? throw new AppException("Project not found!", 404);

        var projectMember = await GetProjectMemberAsync(userId, projectId);

        var isWorkspaceOwner = workspaceMember.Role == WorkspaceRole.WorkspaceOwner;

        var isProjectManager = projectMember?.Role == ProjectRole.ProjectManager;

        var task = await _context.TaskItems
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId && t.IsDeleted)
            ?? throw new AppException("Deleted task does not exist", 404);

        if (!isWorkspaceOwner && !isProjectManager)
            throw new AppException("You are not Authorized to restore a task!", 403);

        task.IsDeleted = false;
        await _context.SaveChangesAsync();
    }

    private async Task<WorkspaceMember?> GetWorkspaceMemberAsync(string userId, Guid workspaceId)
    {
        return await _context.WorkspaceMembers
        .FirstOrDefaultAsync(wm => wm.UserId == userId && wm.WorkspaceId == workspaceId);
    }

    private async Task<ProjectMember?> GetProjectMemberAsync(string userId, Guid projectId)
    {
        return await _context.ProjectMembers
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ProjectId == projectId);
    }

    private async Task<Project?> GetProjectAsync(Guid workspaceId, Guid projectId)
    {
        return await _context.Projects
            .FirstOrDefaultAsync(p => p.WorkspaceId == workspaceId && p.Id == projectId);
    }

    private async Task<TaskItem?> GetTaskAsync(Guid projectId, Guid taskId)
    {
        return await _context.TaskItems
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId);
    }
}