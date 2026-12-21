import React, { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { authApi } from "@/api/authApi";
import { useAuth } from "@/lib/AuthContext";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { LogIn, Mail, Lock, Loader2, Shield } from "lucide-react";
import AuthLayout from "@/components/AuthLayout";
import { safeReturnTo } from "@/lib/authReturnTo";
import GoogleIcon from "@/components/GoogleIcon";

const PROVIDER_LABELS = {
  google: "Google",
  microsoft: "Microsoft / Outlook",
  outlook: "Outlook",
  apple: "Apple",
  linkedin: "LinkedIn",
  orcid: "ORCID",
};

export default function Login() {
  const navigate = useNavigate();
  const { modules, checkUserAuth } = useAuth();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const configuredProviders = (modules?.externalAuthProviders || [])
    .map((p) => (typeof p === "string" ? { provider: p, name: p } : p))
    .filter((p) => {
      const key = String(p.provider || p.key || p.name || "").toLowerCase();
      if (!key) return false;
      if (key === "orcid" && !modules?.enableEngineering) return false;
      return true;
    });

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setLoading(true);
    try {
      const result = await authApi.login({ username: email, password });
      if (result?.requiresMfa) {
        const returnTo = safeReturnTo();
        navigate(`/mfa?from_url=${encodeURIComponent(returnTo)}`);
        return;
      }
      await checkUserAuth();
      navigate(safeReturnTo(), { replace: true });
    } catch (err) {
      setError(err.message || "E-mail ou senha inválidos");
    } finally {
      setLoading(false);
    }
  };

  const handleExternalLogin = async (providerKey) => {
    setError("");
    try {
      const base = (import.meta.env.VITE_BASE_PATH || "/legal/").replace(/\/+$/, "");
      const redirectUri = `${window.location.origin}${base}/oauth/callback/${encodeURIComponent(providerKey)}`;
      const res = await authApi.external.authorize(providerKey, redirectUri);
      if (res?.authorizationUrl) {
        sessionStorage.setItem("ms_legal_oauth_provider", providerKey);
        sessionStorage.setItem("ms_legal_oauth_redirect_uri", redirectUri);
        window.location.assign(res.authorizationUrl);
      }
    } catch (err) {
      setError(err.message || "Não foi possível iniciar o login externo.");
    }
  };

  return (
    <AuthLayout
      icon={LogIn}
      title="Bem-vindo de volta"
      subtitle="Entre na sua conta"
      footer={
        <>
          Ainda não tem conta?{" "}
          <Link to="/register" className="text-primary font-medium hover:underline">
            Criar conta
          </Link>
        </>
      }
    >
      {configuredProviders.length > 0 && (
        <>
          <div className="space-y-2.5 mb-6">
            {configuredProviders.map((entry) => {
              const key = String(entry.provider || entry.key || entry.name || "").toLowerCase();
              const label = entry.displayName || PROVIDER_LABELS[key] || key;
              return (
                <Button
                  key={key}
                  type="button"
                  variant="outline"
                  className="w-full h-11 text-sm font-medium"
                  onClick={() => handleExternalLogin(key)}
                >
                  {key === "google" ? (
                    <GoogleIcon className="w-5 h-5 mr-2" />
                  ) : (
                    <Shield className="w-4 h-4 mr-2 text-muted-foreground" />
                  )}
                  Continuar com {label}
                </Button>
              );
            })}
          </div>

          <div className="relative mb-6">
            <div className="absolute inset-0 flex items-center">
              <div className="w-full border-t border-border" />
            </div>
            <div className="relative flex justify-center text-xs uppercase">
              <span className="bg-card px-3 text-muted-foreground">ou</span>
            </div>
          </div>
        </>
      )}

      {error && (
        <div className="mb-4 p-3 rounded-lg bg-destructive/10 text-destructive text-sm">
          {error}
        </div>
      )}

      <form onSubmit={handleSubmit} className="space-y-4">
        <div className="space-y-2">
          <Label htmlFor="email">E-mail ou Usuário</Label>
          <div className="relative">
            <Mail className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" aria-hidden="true" />
            <Input
              id="email"
              type="text"
              autoComplete="username"
              autoFocus
              placeholder="voce@escritorio.com.br"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="pl-10 h-12"
              required
            />
          </div>
        </div>
        <div className="space-y-2">
          <div className="flex items-center justify-between">
            <Label htmlFor="password">Senha</Label>
            <Link to="/forgot-password" className="text-xs text-primary hover:underline">
              Esqueci minha senha
            </Link>
          </div>
          <div className="relative">
            <Lock className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" aria-hidden="true" />
            <Input
              id="password"
              type="password"
              autoComplete="current-password"
              placeholder="••••••••"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="pl-10 h-12"
              required
            />
          </div>
        </div>
        <Button type="submit" className="w-full h-12 font-medium" disabled={loading}>
          {loading ? (
            <>
              <Loader2 className="w-4 h-4 mr-2 animate-spin" />
              Entrando...
            </>
          ) : (
            "Entrar"
          )}
        </Button>
      </form>
    </AuthLayout>
  );
}
