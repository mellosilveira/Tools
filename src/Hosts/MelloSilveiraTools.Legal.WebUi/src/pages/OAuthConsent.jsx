import React from "react";
import { Link } from "react-router-dom";
import { ShieldCheck } from "lucide-react";
import AuthLayout from "@/components/AuthLayout";

export default function OAuthConsent() {
  return (
    <AuthLayout
      icon={ShieldCheck}
      title="Autorização OAuth"
      subtitle="Gerenciada pelo provedor de identidade configurado"
      footer={
        <Link to="/login" className="text-primary font-medium hover:underline">
          Voltar para o login
        </Link>
      }
    >
      <p className="text-sm text-muted-foreground text-center">
        Use a tela de login para autenticar-se via provedores externos configurados no servidor.
      </p>
    </AuthLayout>
  );
}
