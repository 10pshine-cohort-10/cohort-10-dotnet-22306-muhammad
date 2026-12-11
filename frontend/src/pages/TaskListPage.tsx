import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { deleteTask, getTasks, updateTaskStatus } from "../api/tasksApi";
import { getApiErrorMessage, handleUnauthorized } from "../api/authApi";
import { getValidUserSession } from "../utils/sessionStorage";
import type { TaskItem, TaskItemStatus, TaskPriority } from "../types";

const PRIORITY: Record<TaskPriority, string> = { 1: "Low", 2: "Medium", 3: "High" };
const STATUS: Record<TaskItemStatus, string> = { 1: "Pending", 2: "In Progress", 3: "Completed" };

export default function TaskListPage() {
  const navigate = useNavigate();
  const [tasks, setTasks] = useState<TaskItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [status, setStatus] = useState<TaskItemStatus | "">("");
  const [priority, setPriority] = useState<TaskPriority | "">("");
  const [category, setCategory] = useState("");
  const [search, setSearch] = useState("");
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    let active = true;
    const run = async () => {
      const session = await getValidUserSession();
      if (!active) return;
      if (!session) { navigate("/login", { replace: true }); return; }
      try {
        const res = await getTasks({ status, priority, category, search });
        if (!active) return;
        setTasks(res.data);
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
  }, [status, priority, category, search, navigate, reloadKey]);

  const refresh = () => {
    setLoading(true);
    setReloadKey((k) => k + 1);
  };

  const onDelete = async (id: number) => {
    if (!window.confirm("Delete this task?")) return;
    try {
      await deleteTask(id);
      refresh();
    } catch (err) {
      const session = await getValidUserSession();
      if (await handleUnauthorized(err, session?.token)) { navigate("/login", { replace: true }); return; }
      setError(getApiErrorMessage(err));
    }
  };

  const onStatusChange = async (id: number, next: TaskItemStatus) => {
    try {
      await updateTaskStatus(id, next);
      refresh();
    } catch (err) {
      const session = await getValidUserSession();
      if (await handleUnauthorized(err, session?.token)) { navigate("/login", { replace: true }); return; }
      setError(getApiErrorMessage(err));
    }
  };

  return (
    <div>
      <div style={{ display: "flex", justifyContent: "space-between", gap: 12, alignItems: "center", flexWrap: "wrap" }}>
        <h1 style={{ margin: 0 }}>Tasks</h1>
        <Link to="/tasks/new" style={{ padding: "10px 14px", background: "#111827", color: "#fff", borderRadius: 6, textDecoration: "none" }}>New Task</Link>
      </div>

      <div style={{ display: "flex", gap: 10, flexWrap: "wrap", marginTop: 16, marginBottom: 12 }}>
        <label style={{ display: "flex", flexDirection: "column", fontSize: 13 }}>
          Status
          <select value={status} onChange={(e) => { setLoading(true); setStatus(e.target.value === "" ? "" : (Number(e.target.value) as TaskItemStatus)); }}>
            <option value="">All</option>
            <option value={1}>Pending</option>
            <option value={2}>In Progress</option>
            <option value={3}>Completed</option>
          </select>
        </label>
        <label style={{ display: "flex", flexDirection: "column", fontSize: 13 }}>
          Priority
          <select value={priority} onChange={(e) => { setLoading(true); setPriority(e.target.value === "" ? "" : (Number(e.target.value) as TaskPriority)); }}>
            <option value="">All</option>
            <option value={1}>Low</option>
            <option value={2}>Medium</option>
            <option value={3}>High</option>
          </select>
        </label>
        <label style={{ display: "flex", flexDirection: "column", fontSize: 13 }}>
          Category
          <input value={category} onChange={(e) => { setLoading(true); setCategory(e.target.value); }} placeholder="Category" />
        </label>
        <label style={{ display: "flex", flexDirection: "column", fontSize: 13 }}>
          Search
          <input value={search} onChange={(e) => { setLoading(true); setSearch(e.target.value); }} placeholder="Title/description" />
        </label>
        <button type="button" onClick={() => { setLoading(true); setStatus(""); setPriority(""); setCategory(""); setSearch(""); }} style={{ alignSelf: "end", padding: "6px 10px" }}>Reset</button>
      </div>

      {error && <p role="alert" style={{ color: "#b91c1c" }}>{error}</p>}
      {loading ? <p>Loading tasks...</p> : tasks.length === 0 ? <p style={{ color: "#6b7280" }}>No tasks found.</p> : (
        <div style={{ display: "grid", gap: 10 }}>
          {tasks.map((t) => (
            <div key={t.id} style={{ border: "1px solid #e5e7eb", borderRadius: 8, padding: 14, background: "#fff" }}>
              <div style={{ display: "flex", justifyContent: "space-between", gap: 12, flexWrap: "wrap" }}>
                <div>
                  <Link to={`/tasks/${t.id}`} style={{ fontSize: 18, fontWeight: 600, color: "#111827" }}>{t.title}</Link>
                  <div style={{ fontSize: 13, color: "#6b7280", marginTop: 4 }}>
                    {STATUS[t.status]} | {PRIORITY[t.priority]} | {t.category}
                    {t.dueDate ? ` | Due ${t.dueDate.slice(0, 10)}` : ""}
                  </div>
                  <div style={{ fontSize: 13, color: "#6b7280", marginTop: 4 }}>
                    Assigned: {t.assignedToName ?? "Unassigned"} | Created by: {t.createdByName}
                  </div>
                </div>
                <div style={{ display: "flex", gap: 8, alignItems: "center", flexWrap: "wrap" }}>
                  <label style={{ fontSize: 13 }}>
                    Status{" "}
                    <select aria-label={`Status for ${t.title}`} value={t.status} onChange={(e) => void onStatusChange(t.id, Number(e.target.value) as TaskItemStatus)}>
                      <option value={1}>Pending</option>
                      <option value={2}>In Progress</option>
                      <option value={3}>Completed</option>
                    </select>
                  </label>
                  <Link to={`/tasks/${t.id}/edit`}>Edit</Link>
                  <button onClick={() => void onDelete(t.id)} style={{ color: "#991b1b" }}>Delete</button>
                </div>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
