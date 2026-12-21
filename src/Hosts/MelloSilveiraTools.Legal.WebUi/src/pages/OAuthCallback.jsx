import React, { useEffect, useState } from "react";
import { useNavigate, useParams, useSearchParams, Link } from "react-router-dom";
import { Loader2, AlertTriangle } from "lucide-react";
import { authApi } from "@/api/authApi";
import { useAuth } from "@/lib/AuthContext";
import AuthLayout from "@/components/AuthLayout";

export default function OAuthCallback() {
  const { provider: routeProvider } = useParams();
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const { checkUserAuth } = useAuth();
  const [error, setError] = useState("");

  useEffect(() => {
    let cancelled = false;
    const run = async () => {
      const code = searchParams.get("code");
      const state = searchParams.get("state");
      const provider = routeProvider || sessionStorage.getItem("ms_legal_oauth_provider") || "google";
      const base = (import.meta.env.VITE_BASE_PATH || "/legal/").replace(/\/+$/, "");
      const redirectUri =
        sessionStorage.getItem("ms_legal_oauth_redirect_uri") ||
        `${window.location.origin}${base}/oauth/callback/${encodeURIComponent(provider)}`;

      if (!code) {
        if (!cancelled) setError("Código de autorização não informado pelo provedor.");
        return;
      }

      try {
        const result = await authApi.external.callback(provider, { code, redirectUri, state });
        if (cancelled) return;
        if (result?.requiresMfa) {
          navigate("/mfa?from_url=/", { replace: true });
          return;
        }
        await checkUserAuth();
        navigate("/", { replace: true });
      } catch (err) {
        if (!cancelled) {
          setError(err.message || "Falha ao concluir autenticação externa.");
        }
      }
    };

    run();
    return () => {
      cancelled = true;
    };
  }, [routeProvider, searchParams, navigate, checkUserAuth]);

  if (error) {
    return (
      <AuthLayout
        icon={AlertTriangle}
        title="Não foi possível autenticar"
        subtitle="Ocorreu um problema no login externo"
        footer={
          <Link to="/login" className="text-primary font-medium hover:underline">
            Voltar para o login
          </Link>
        }
      >
        <div className="p-3 rounded-lg bg-destructive/10 text-destructive text-sm text-center">
          {error}
        </div>
      </AuthLayout>
    );
  }

  return (
    <div className="min-h-screen flex flex-col items-center justify-center bg-background gap-3">
      <Loader2 className="w-8 h-8 animate-spin text-primary" />
      <p className="text-sm text-muted-foreground">Concluindo autenticação...</p>
    </div>
  );
}
