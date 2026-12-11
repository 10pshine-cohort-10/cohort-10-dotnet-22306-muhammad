import { api } from "./authApi";
import type { AssigneeOption, CreateTaskPayload, TaskFilters, TaskItem, TaskItemStatus, UpdateTaskPayload } from "../types";

export const getTasks = (filters?: TaskFilters) => {
  const params: Record<string, string | number> = {};
  if (filters?.status) params.status = filters.status;
  if (filters?.priority) params.priority = filters.priority;
  if (filters?.category?.trim()) params.category = filters.category.trim();
  if (filters?.search?.trim()) params.search = filters.search.trim();
  return api.get<TaskItem[]>("/tasks", { params });
};

export const getTaskById = (id: number) => api.get<TaskItem>(`/tasks/${id}`);

export const createTask = (data: CreateTaskPayload) =>
  api.post<TaskItem>("/tasks", data);

export const updateTask = (id: number, data: UpdateTaskPayload) =>
  api.put<TaskItem>(`/tasks/${id}`, data);

export const updateTaskStatus = (id: number, status: TaskItemStatus) =>
  api.patch<TaskItem>(`/tasks/${id}/status`, { status });

export const deleteTask = (id: number) => api.delete(`/tasks/${id}`);

export const getAssignees = () => api.get<AssigneeOption[]>("/tasks/assignees");
