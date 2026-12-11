import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { deleteTask, getTaskById, updateTaskStatus } from "../api/tasksApi";
import { getApiErrorMessage, handleUnauthorized } from "../api/authApi";
import { getValidUserSession } from "../utils/sessionStorage";
import type { TaskItem, TaskItemStatus } from "../types";

const STATUS: Record<TaskItemStatus, string> = { 1: "Pending", 2: "In Progress", 3: "Completed" };
const PRIORITY = { 1: "Low", 2: "Medium", 3: "High" } as const;

export default function TaskDetailPage() {
  const { id } = useParams();
  const taskId = Number(id);
  const navigate = useNavigate();
  const [task, setTask] = useState<TaskItem | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    const run = async () => {
      if (!Number.isFinite(taskId)) { setError("Invalid task id."); setLoading(false); return; }
      const session = await getValidUserSession();
      if (!active) return;
      if (!session) { navigate("/login", { replace: true }); return; }
      try {
        const res = await getTaskById(taskId);
        if (!active) return;
        setTask(res.data);
        setError(null);
      } catch (err) {
        if (!active) return;
        const current = await getValidUserSession();
        if (await handleUnauthorized(err, current?.token)) { navigate("/login", { replace: true }); return; }
        setError(getApiErrorMessage(err));
      } finally {
        if (active) setLoading(false);
      }
    };
    void run();
    return () => { active = false; };
  }, [taskId, navigate]);

  const onDelete = async () => {
    if (!task || !window.confirm("Delete this task?")) return;
    try {
      await deleteTask(task.id);
      navigate("/tasks");
    } catch (err) {
      const session = await getValidUserSession();
      if (await handleUnauthorized(err, session?.token)) { navigate("/login", { replace: true }); return; }
      setError(getApiErrorMessage(err));
    }
  };

  const onStatus = async (next: TaskItemStatus) => {
    if (!task) return;
    try {
      const res = await updateTaskStatus(task.id, next);
      setTask(res.data);
    } catch (err) {
      const session = await getValidUserSession();
      if (await handleUnauthorized(err, session?.token)) { navigate("/login", { replace: true }); return; }
      setError(getApiErrorMessage(err));
    }
  };

  if (loading) return <p>Loading task...</p>;
  if (error) return <div><p role="alert" style={{ color: "#b91c1c" }}>{error}</p><Link to="/tasks">Back to tasks</Link></div>;
  if (!task) return <p>Task not found.</p>;

  return (
    <div>
      <div style={{ display: "flex", justifyContent: "space-between", gap: 12, flexWrap: "wrap", alignItems: "center" }}>
        <h1 style={{ margin: 0 }}>{task.title}</h1>
        <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
          <Link to={`/tasks/${task.id}/edit`} style={{ padding: "8px 12px", border: "1px solid #d1d5db", borderRadius: 6, textDecoration: "none" }}>Edit</Link>
          <button onClick={() => void onDelete()} style={{ padding: "8px 12px", border: "1px solid #fca5a5", background: "#fee2e2", color: "#991b1b", borderRadius: 6 }}>Delete</button>
        </div>
      </div>

      <div style={{ marginTop: 16, display: "grid", gap: 10, maxWidth: 760 }}>
        <div><strong>Status:</strong> {STATUS[task.status]}</div>
        <div><strong>Priority:</strong> {PRIORITY[task.priority]}</div>
        <div><strong>Category:</strong> {task.category}</div>
        <div><strong>Due date:</strong> {task.dueDate ? task.dueDate.slice(0, 10) : "None"}</div>
        <div><strong>Assigned to:</strong> {task.assignedToName ?? "Unassigned"}</div>
        <div><strong>Created by:</strong> {task.createdByName}</div>
        <div><strong>Description:</strong><div style={{ whiteSpace: "pre-wrap", marginTop: 4 }}>{task.description || "(none)"}</div></div>
        <div><strong>Created:</strong> {new Date(task.createdAt).toLocaleString()}</div>
        <div><strong>Updated:</strong> {task.updatedAt ? new Date(task.updatedAt).toLocaleString() : "Never"}</div>
      </div>

      <div style={{ marginTop: 20, display: "flex", gap: 8, alignItems: "center", flexWrap: "wrap" }}>
        <label htmlFor="statusSelect"><strong>Update status:</strong></label>
        <select id="statusSelect" value={task.status} onChange={(e) => void onStatus(Number(e.target.value) as TaskItemStatus)}>
          <option value={1}>Pending</option>
          <option value={2}>In Progress</option>
          <option value={3}>Completed</option>
        </select>
        <Link to="/tasks" style={{ marginLeft: 8 }}>Back to list</Link>
      </div>
    </div>
  );
}
