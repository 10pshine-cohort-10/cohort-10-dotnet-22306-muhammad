export type TaskPriority = 1 | 2 | 3;
export type TaskItemStatus = 1 | 2 | 3;

export interface TaskItem {
  id: number;
  title: string;
  description?: string | null;
  priority: TaskPriority;
  status: TaskItemStatus;
  category: string;
  dueDate?: string | null;
  createdAt: string;
  updatedAt?: string | null;
  createdByUserId: number;
  createdByName: string;
  assignedToUserId?: number | null;
  assignedToName?: string | null;
}

export interface CreateTaskPayload {
  title: string;
  description?: string;
  priority: TaskPriority;
  category: string;
  dueDate?: string | null;
  assignedToUserId?: number | null;
}

export interface UpdateTaskPayload extends CreateTaskPayload {
  status: TaskItemStatus;
}

export interface AssigneeOption {
  id: number;
  fullName: string;
  email: string;
}

export interface TaskFilters {
  status?: TaskItemStatus | "";
  priority?: TaskPriority | "";
  category?: string;
  search?: string;
}

export interface DashboardStats {
  total: number;
  pending: number;
  inProgress: number;
  completed: number;
  scope: "AllTasks" | "UserTasks";
}

export interface UserProfile {
  id: number;
  fullName: string;
  email: string;
  role: string;
  createdAt: string;
}
