import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { getDashboardStats, getApiErrorMessage, handleUnauthorized } from "../api/authApi";
import { getValidUserSession } from "../utils/sessionStorage";
import type { DashboardStats } from "../types";

export default function DashboardPage() {
  const navigate = useNavigate();
  const [stats, setStats] = useState<DashboardStats | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    (async () => {
      try {
        const session = await getValidUserSession();
        if (!session) { navigate("/login", { replace: true }); return; }
        const res = await getDashboardStats();
        if (!active) return;
        setStats(res.data);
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
  }, [navigate]);

  if (loading) return <p>Loading dashboard...</p>;
  if (error) return <div role="alert" style={{ color: "#b91c1c" }}><p>{error}</p><button onClick={() => window.location.reload()}>Retry</button></div>;
  if (!stats) return <p>No dashboard data.</p>;

  const cards = [
    { label: "Total", value: stats.total, color: "#111827", bg: "#f3f4f6" },
    { label: "Pending", value: stats.pending, color: "#92400e", bg: "#fef3c7" },
    { label: "In Progress", value: stats.inProgress, color: "#075985", bg: "#e0f2fe" },
    { label: "Completed", value: stats.completed, color: "#166534", bg: "#dcfce7" },
  ];

  return (
    <div>
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 12, flexWrap: "wrap" }}>
        <div>
          <h1 style={{ margin: 0 }}>Dashboard</h1>
          <p style={{ color: "#6b7280", marginTop: 6 }}>{stats.scope === "AllTasks" ? "All tasks (Admin view)" : "Your tasks"}</p>
        </div>
        <Link to="/tasks/new" style={{ padding: "10px 14px", background: "#111827", color: "#fff", borderRadius: 6, textDecoration: "none" }}>New Task</Link>
      </div>

      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(180px, 1fr))", gap: 16, marginTop: 20 }}>
        {cards.map((c) => (
          <div key={c.label} style={{ padding: 20, borderRadius: 10, background: c.bg, border: "1px solid #e5e7eb" }}>
            <div style={{ fontSize: 13, color: "#4b5563", fontWeight: 600 }}>{c.label}</div>
            <div style={{ fontSize: 32, fontWeight: 700, color: c.color, marginTop: 8 }}>{c.value}</div>
          </div>
        ))}
      </div>

      <div style={{ marginTop: 24, padding: 16, border: "1px solid #e5e7eb", borderRadius: 8, background: "#fff" }}>
        <h2 style={{ marginTop: 0, fontSize: 18 }}>Quick links</h2>
        <div style={{ display: "flex", gap: 12, flexWrap: "wrap" }}>
          <Link to="/tasks">View task list</Link>
          <Link to="/tasks/new">Create a task</Link>
          <Link to="/profile">My profile</Link>
        </div>
      </div>
    </div>
  );
}
