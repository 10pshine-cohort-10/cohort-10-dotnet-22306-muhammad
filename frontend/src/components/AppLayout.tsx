import { NavLink, Outlet, useNavigate } from "react-router-dom";
import { useEffect, useState } from "react";
import { clearSession, getValidUserSession, subscribeToSessionChanges, type UserSession } from "../utils/sessionStorage";

const linkStyle = ({ isActive }: { isActive: boolean }) => ({
  padding: "8px 10px",
  borderRadius: 6,
  textDecoration: "none",
  color: isActive ? "#111827" : "#374151",
  background: isActive ? "#e5e7eb" : "transparent",
  fontWeight: isActive ? 600 : 400,
});

export default function AppLayout() {
  const navigate = useNavigate();
  const [user, setUser] = useState<UserSession | null>(null);
  const [logoutError, setLogoutError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    const sync = () => {
      getValidUserSession()
        .then((session) => {
          if (!active) return;
          setUser(session);
          if (!session) navigate("/login", { replace: true });
        })
        .catch(() => {
          if (!active) return;
        });
    };
    sync();
    const unsub = subscribeToSessionChanges(sync);
    return () => { active = false; unsub(); };
  }, [navigate]);

const onLogout = async () => {
  setLogoutError(null);
  try {
    await clearSession();
    navigate("/login", { replace: true });
  } catch {
    setLogoutError("Logout failed: unable to clear local session. Please try again.");
  }
};

  return (
    <div style={{ maxWidth: 1100, margin: "0 auto", padding: 20, fontFamily: "system-ui, sans-serif" }}>
      <header style={{ display: "flex", justifyContent: "space-between", gap: 12, alignItems: "center", borderBottom: "1px solid #e5e7eb", paddingBottom: 12, marginBottom: 20, flexWrap: "wrap" }}>
        <div>
          <div style={{ fontSize: 20, fontWeight: 700, color: "#111827" }}>Task Management</div>
          <div style={{ fontSize: 13, color: "#6b7280" }}>
            {user ? `${user.fullName} (${user.role})` : "Signed in"}
          </div>
        </div>
        <nav style={{ display: "flex", gap: 8, alignItems: "center", flexWrap: "wrap" }}>
          <NavLink to="/dashboard" style={linkStyle}>Dashboard</NavLink>
          <NavLink to="/tasks" style={linkStyle}>Tasks</NavLink>
          <NavLink to="/profile" style={linkStyle}>Profile</NavLink>
          <button onClick={onLogout} style={{ padding: "8px 10px", borderRadius: 6, border: "1px solid #fca5a5", background: "#fee2e2", color: "#991b1b", cursor: "pointer" }}>
            Logout
          </button>
        </nav>
      </header>
      {logoutError && (
  <p role="alert" style={{ color: "#b91c1c", background: "#fef2f2", border: "1px solid #fecaca", padding: "8px 12px", borderRadius: 6, marginBottom: 16 }}>
    {logoutError}
  </p>
)}
      <Outlet />
    </div>
  );
}
