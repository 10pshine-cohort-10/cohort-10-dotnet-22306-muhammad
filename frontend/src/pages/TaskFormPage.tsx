import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { createTask, getAssignees, getTaskById, updateTask } from "../api/tasksApi";
import { getApiErrorMessage, handleUnauthorized } from "../api/authApi";
import { getValidUserSession } from "../utils/sessionStorage";
import type { AssigneeOption, TaskItemStatus, TaskPriority } from "../types";

export default function TaskFormPage() {
  const { id } = useParams();
  const editingId = id ? Number(id) : null;
  const isEdit = editingId !== null && Number.isFinite(editingId);
  const navigate = useNavigate();
  const today = new Date().toISOString().split("T")[0];

  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [priority, setPriority] = useState<TaskPriority>(2);
  const [status, setStatus] = useState<TaskItemStatus>(1);
  const [category, setCategory] = useState("General");
  const [dueDate, setDueDate] = useState("");
  const [initialDueDate, setInitialDueDate] = useState("");
  const [assignedToUserId, setAssignedToUserId] = useState<number | "">("");
  const [assignees, setAssignees] = useState<AssigneeOption[]>([]);
  const [loading, setLoading] = useState(true);
  const [editReady, setEditReady] = useState(!isEdit);
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

useEffect(() => {
  let active = true;
  (async () => {
    try {
        const [assigneesRes, taskRes] = await Promise.all([
        getAssignees(),
        isEdit && editingId !== null ? getTaskById(editingId) : Promise.resolve(null),
      ]);
      if (!active) return;
      setAssignees(assigneesRes.data);
      if (taskRes) {
        const t = taskRes.data;
        setTitle(t.title);
        setDescription(t.description ?? "");
        setPriority(t.priority);
        setStatus(t.status);
        setCategory(t.category);
        const loadedDueDate = t.dueDate ? t.dueDate.slice(0, 10) : "";
        setDueDate(loadedDueDate);
        setInitialDueDate(loadedDueDate);
        setAssignedToUserId(t.assignedToUserId ?? "");
        setEditReady(true);
      }
    } catch (err) {
      if (!active) return;
      const session = await getValidUserSession();
      if (await handleUnauthorized(err, session?.token)) { navigate("/login", { replace: true }); return; }
      setError(getApiErrorMessage(err));
    } finally {
      if (active) setLoading(false);
    }
  })();
  return () => { active = false; };
}, [editingId, isEdit, loadAttempt, navigate]);

  const onSubmit = async (e: React.FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (isEdit && !editReady) return;
    setError(null);
    const isDueDateChanged = !isEdit || dueDate !== initialDueDate;
    if (dueDate && isDueDateChanged && dueDate < today) {
      setError("Due date cannot be in the past.");
      return;
    }
    setSaving(true);
    try {
      const payload = {
        title: title.trim(),
        description: description.trim() || undefined,
        priority,
        category: category.trim(),
        dueDate: dueDate ? `${dueDate}T00:00:00Z` : null,
        assignedToUserId: assignedToUserId === "" ? null : Number(assignedToUserId),
      };

      if (isEdit && editingId !== null) {
        await updateTask(editingId, { ...payload, status });
        navigate(`/tasks/${editingId}`);
      } else {
        const res = await createTask(payload);
        navigate(`/tasks/${res.data.id}`);
      }
    } catch (err) {
      const session = await getValidUserSession();
      if (await handleUnauthorized(err, session?.token)) { navigate("/login", { replace: true }); return; }
      setError(getApiErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  if (loading) return <p>Loading form...</p>;
  if (isEdit && !editReady) {
  return (
    <div style={{ maxWidth: 760 }}>
      <h1 style={{ marginTop: 0 }}>Edit Task #{editingId}</h1>
      {error && <p role="alert" style={{ color: "#b91c1c" }}>{error}</p>}
      <div style={{ display: "flex", gap: 10, marginTop: 12 }}>
        <button
          type="button"
          onClick={() => {
            setLoading(true);
             setError(null);
            setEditReady(false);
            setLoadAttempt((n) => n + 1);
          }}
          style={{ padding: "10px 14px", background: "#111827", color: "#fff", border: "none", borderRadius: 6, cursor: "pointer" }}
        >
          Retry
        </button>
        <Link to="/tasks" style={{ padding: "10px 14px" }}>Back to Tasks</Link>
      </div>
    </div>
  );
}

  return (
    <div style={{ maxWidth: 760 }}>
      <h1 style={{ marginTop: 0 }}>{isEdit ? `Edit Task #${editingId}` : "New Task"}</h1>
      {error && <p role="alert" style={{ color: "#b91c1c" }}>{error}</p>}
      <form onSubmit={onSubmit} style={{ display: "grid", gap: 12 }}>
        <div>
          <label htmlFor="title" style={{ display: "block", marginBottom: 4 }}>Title *</label>
          <input id="title" value={title} onChange={(e) => setTitle(e.target.value)} required maxLength={150} style={{ width: "100%", padding: 8, boxSizing: "border-box" }} />
        </div>
        <div>
          <label htmlFor="description" style={{ display: "block", marginBottom: 4 }}>Description</label>
          <textarea id="description" value={description} onChange={(e) => setDescription(e.target.value)} maxLength={1000} rows={4} style={{ width: "100%", padding: 8, boxSizing: "border-box" }} />
        </div>
        <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(180px, 1fr))", gap: 12 }}>
          <div>
            <label htmlFor="priority" style={{ display: "block", marginBottom: 4 }}>Priority</label>
            <select id="priority" value={priority} onChange={(e) => setPriority(Number(e.target.value) as TaskPriority)} style={{ width: "100%", padding: 8 }}>
              <option value={1}>Low</option>
              <option value={2}>Medium</option>
              <option value={3}>High</option>
            </select>
          </div>
          {isEdit && (
            <div>
              <label htmlFor="status" style={{ display: "block", marginBottom: 4 }}>Status</label>
              <select id="status" value={status} onChange={(e) => setStatus(Number(e.target.value) as TaskItemStatus)} style={{ width: "100%", padding: 8 }}>
                <option value={1}>Pending</option>
                <option value={2}>In Progress</option>
                <option value={3}>Completed</option>
              </select>
            </div>
          )}
          <div>
            <label htmlFor="category" style={{ display: "block", marginBottom: 4 }}>Category *</label>
            <input id="category" value={category} onChange={(e) => setCategory(e.target.value)} required maxLength={50} style={{ width: "100%", padding: 8, boxSizing: "border-box" }} />
          </div>
          <div>
            <label htmlFor="dueDate" style={{ display: "block", marginBottom: 4 }}>Due Date</label>
            <input id="dueDate" type="date" value={dueDate} min={!isEdit ? today : undefined} onChange={(e) => setDueDate(e.target.value)} style={{ width: "100%", padding: 8, boxSizing: "border-box" }} />
          </div>
          <div>
            <label htmlFor="assignee" style={{ display: "block", marginBottom: 4 }}>Assign To</label>
            <select id="assignee" value={assignedToUserId} onChange={(e) => setAssignedToUserId(e.target.value === "" ? "" : Number(e.target.value))} style={{ width: "100%", padding: 8 }}>
              <option value="">Unassigned</option>
              {assignees.map((a) => <option key={a.id} value={a.id}>{a.fullName} ({a.email})</option>)}
            </select>
          </div>
        </div>
        <div style={{ display: "flex", gap: 10, marginTop: 8 }}>
          <button type="submit" disabled={saving} style={{ padding: "10px 14px", background: "#111827", color: "#fff", border: "none", borderRadius: 6, cursor: "pointer" }}>
            {saving ? "Saving..." : isEdit ? "Update Task" : "Create Task"}
          </button>
          <Link to={isEdit && editingId !== null ? `/tasks/${editingId}` : "/tasks"} style={{ padding: "10px 14px" }}>Cancel</Link>
        </div>
      </form>
    </div>
  );
}
