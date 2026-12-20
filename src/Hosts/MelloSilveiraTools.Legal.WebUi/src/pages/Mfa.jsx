import React, { useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Loader2, Lock, Mail, Shield } from "lucide-react";
import GoogleIcon from "@/components/GoogleIcon";
import MfaFlow from "@/components/MfaFlow";
import MfaManage from "@/components/MfaManage";
import { MfaHeader, MfaNotice, MfaScreen } from "@/components/MfaParts";
import { useAuth } from "@/lib/AuthContext";
import { finishSignIn, resumeMfa, signInToManageMfa, signInWithProvider } from "@/lib/authMfaFlow";
import { safeReturnTo } from "@/lib/authReturnTo";

const PROVIDER_LABELS = {
  google: "Google",
  microsoft: "Microsoft / Outlook",
  outlook: "Outlook",
  apple: "Apple",
  linkedin: "LinkedIn",
  orcid: "ORCID",
};

// /mfa: finaliza um login que exige segundo fator e, aberto diretamente,
// permite gerenciar a autenticação em dois fatores.
export default function Mfa() {
  const returnTo = safeReturnTo();
  const [challenge, setChallenge] = useState(null);
  const [managing, setManaging] = useState(null);
  const [resuming, setResuming] = useState(true);
  const [error, setError] = useState(null);

  useEffect(() => {
    resumeMfa()
      .then((result) => {
        if (result?.access_token) return finishSignIn(result.access_token, returnTo);
        if (result) setChallenge(result);
        setResuming(false);
      })
      .catch((err) => { setError(err); setResuming(false); });
  }, []);

  if (resuming) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-background">
        <Loader2 className="w-8 h-8 animate-spin text-muted-foreground" />
      </div>
    );
  }
  return (
    <MfaScreen>
      {managing ? <MfaManage session={managing} returnTo={returnTo} />
        : challenge ? <MfaFlow challenge={challenge} returnTo={returnTo} onManage={setManaging} />
        : <ConfirmIdentity returnTo={returnTo} onChallenge={setChallenge} initialError={error} />}
    </MfaScreen>
  );
}

// Alterar configurações de dois fatores exige confirmar a identidade novamente.
function ConfirmIdentity({ returnTo, onChallenge, initialError }) {
  const { appPublicSettings: publicConfig, isLoadingPublicSettings } = useAuth();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState(initialError);
  const [busy, setBusy] = useState(false);

  const submit = async (e) => {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      onChallenge(await signInToManageMfa(email, password));
    } catch (err) {
      setError(err);
      setBusy(false);
    }
  };

  const withProvider = (provider) => signInWithProvider(provider, returnTo).catch(setError);
  const configuredProviders = (publicConfig?.externalAuthProviders || [])
    .map((p) => (typeof p === "string" ? { provider: p, name: p } : p))
    .filter((p) => {
      const key = String(p.provider || p.key || p.name || "").toLowerCase();
      if (!key) return false;
      if (key === "orcid" && !publicConfig?.enableEngineering) return false;
      return true;
    });

  return (
    <>
      <MfaHeader title="Confirme sua identidade" description="Entre para continuar e gerenciar a autenticação em dois fatores" />
      <MfaNotice error={error} />
      {isLoadingPublicSettings && !error && <Loader2 className="mx-auto w-6 h-6 animate-spin text-muted-foreground" />}
      {!isLoadingPublicSettings && (
        <div className="space-y-4">
          {configuredProviders.map((entry) => {
            const key = String(entry.provider || entry.key || entry.name || "").toLowerCase();
            const label = entry.displayName || PROVIDER_LABELS[key] || key;
            return (
              <Button key={key} variant="outline" className="w-full h-12 text-sm font-medium" onClick={() => withProvider(key)}>
                {key === "google" ? (
                  <GoogleIcon className="w-5 h-5 mr-2" />
                ) : (
                  <Shield className="w-4 h-4 mr-2 text-muted-foreground" />
                )}
                Continuar com {label}
              </Button>
            );
          })}
          {configuredProviders.length > 0 && (
            <div className="relative">
              <div className="absolute inset-0 flex items-center">
                <div className="w-full border-t border-border" />
              </div>
              <div className="relative flex justify-center text-xs uppercase">
                <span className="bg-card px-3 text-muted-foreground">ou</span>
              </div>
            </div>
          )}
          <form onSubmit={submit} className="space-y-4">
            <div className="space-y-2">
              <Label htmlFor="mfa-email">E-mail ou Usuário</Label>
              <div className="relative">
                <Mail className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" aria-hidden="true" />
                <Input id="mfa-email" type="text" autoComplete="username" placeholder="voce@escritorio.com.br" value={email}
                  onChange={(e) => setEmail(e.target.value)} className="pl-10 h-12" required />
              </div>
            </div>
            <div className="space-y-2">
              <Label htmlFor="mfa-password">Senha</Label>
              <div className="relative">
                <Lock className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" aria-hidden="true" />
                <Input id="mfa-password" type="password" autoComplete="current-password" placeholder="••••••••" value={password}
                  onChange={(e) => setPassword(e.target.value)} className="pl-10 h-12" required />
              </div>
            </div>
            <Button type="submit" className="w-full h-12 font-medium" disabled={busy}>
              {busy && <Loader2 className="w-4 h-4 mr-2 animate-spin" />}
              Continuar
            </Button>
          </form>
        </div>
      )}
    </>
  );
}
