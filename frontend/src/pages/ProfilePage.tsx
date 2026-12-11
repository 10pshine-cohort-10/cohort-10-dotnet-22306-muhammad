import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { getApiErrorMessage, getMe, handleUnauthorized } from "../api/authApi";
import { clearSession, getValidUserSession } from "../utils/sessionStorage";
import type { UserProfile } from "../types";

export default function ProfilePage() {
  const navigate = useNavigate();
  const [profile, setProfile] = useState<UserProfile | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [logoutError, setLogoutError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    (async () => {
      try {
        const session = await getValidUserSession();
        if (!session) { navigate("/login", { replace: true }); return; }
        const res = await getMe();
        if (!active) return;
        setProfile(res.data);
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

const logout = async () => {
  setLogoutError(null);
  try {
    await clearSession();
    navigate("/login", { replace: true });
  } catch {
    setLogoutError("Logout failed: unable to clear local session. Please try again.");
  }
};
  if (loading) return <p>Loading profile...</p>;
  if (error) return <p role="alert" style={{ color: "#b91c1c" }}>{error}</p>;
  if (!profile) return <p>No profile data.</p>;

  return (
    <div style={{ maxWidth: 640 }}>
      <h1 style={{ marginTop: 0 }}>Profile</h1>
      {logoutError && (
  <p role="alert" style={{ color: "#b91c1c", background: "#fef2f2", border: "1px solid #fecaca", padding: "8px 12px", borderRadius: 6, marginBottom: 16 }}>
    {logoutError}
  </p>
)}
      <div style={{ border: "1px solid #e5e7eb", borderRadius: 8, padding: 16, background: "#fff", display: "grid", gap: 10 }}>
        <div><strong>Name:</strong> {profile.fullName}</div>
        <div><strong>Email:</strong> {profile.email}</div>
        <div><strong>Role:</strong> {profile.role}</div>
        <div><strong>User ID:</strong> {profile.id}</div>
        <div><strong>Created:</strong> {new Date(profile.createdAt).toLocaleString()}</div>
      </div>
      <button onClick={() => void logout()} style={{ marginTop: 16, padding: "10px 14px", borderRadius: 6, border: "1px solid #fca5a5", background: "#fee2e2", color: "#991b1b", cursor: "pointer" }}>
        Logout
      </button>
    </div>
  );
}
