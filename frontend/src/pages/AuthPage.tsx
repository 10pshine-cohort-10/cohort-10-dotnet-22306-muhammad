import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { loginUser, registerUser } from "../api/authApi";
import { saveSession } from "../utils/sessionStorage";
import { getApiErrorMessage } from "../api/authApi";

export default function AuthPage() {
  const [isLogin, setIsLogin] = useState(true);
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const navigate = useNavigate();

  const handleSubmit = async (e: React.FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const res = isLogin
        ? await loginUser({ email, password })
        : await registerUser({ fullName, email, password });

      await saveSession(res.data);
      navigate("/dashboard");
    } catch (err: unknown) {
      setError(getApiErrorMessage(err, "Authentication failed."));
    } finally {
      setLoading(false);
    }
  };

  return (
    <div style={{ maxWidth: 420, margin: "4rem auto", fontFamily: "system-ui, sans-serif" }}>
      <h1 style={{ marginBottom: 8 }}>{isLogin ? "Log In" : "Sign Up"}</h1>
      <p style={{ marginTop: 0, color: "#4b5563" }}>Task Management Tool</p>
      {error && <p role="alert" style={{ color: "#b91c1c" }}>{error}</p>}
      <form onSubmit={handleSubmit} style={{ display: "flex", flexDirection: "column", gap: 12 }}>
        {!isLogin && (
          <div>
            <label htmlFor="fullName" style={{ display: "block", marginBottom: 4 }}>Full Name</label>
            <input
              id="fullName"
              name="fullName"
              type="text"
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              required={!isLogin}
              autoComplete="name"
              style={{ width: "100%", padding: 8, boxSizing: "border-box" }}
            />
          </div>
        )}
        <div>
          <label htmlFor="email" style={{ display: "block", marginBottom: 4 }}>Email</label>
          <input
            id="email"
            name="email"
            type="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            required
            autoComplete="email"
            style={{ width: "100%", padding: 8, boxSizing: "border-box" }}
          />
        </div>
        <div>
          <label htmlFor="password" style={{ display: "block", marginBottom: 4 }}>Password</label>
          <input
            id="password"
            name="password"
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            minLength={6}
            required
            autoComplete={isLogin ? "current-password" : "new-password"}
            style={{ width: "100%", padding: 8, boxSizing: "border-box" }}
          />
        </div>
        <button type="submit" disabled={loading} style={{ padding: "10px 12px", cursor: "pointer" }}>
          {loading ? "Please wait..." : isLogin ? "Log In" : "Create Account"}
        </button>
      </form>
      <button
        type="button"
        onClick={() => { setIsLogin(!isLogin); setError(""); }}
        style={{ marginTop: 12, background: "none", border: "none", color: "#2563eb", cursor: "pointer", padding: 0 }}
      >
        {isLogin ? "Need an account? Sign Up" : "Already have an account? Log In"}
      </button>
    </div>
  );
}
