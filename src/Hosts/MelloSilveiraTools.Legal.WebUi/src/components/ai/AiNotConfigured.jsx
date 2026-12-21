import React from 'react';
import { Link } from 'react-router-dom';
import { Cpu, ArrowRight } from 'lucide-react';
import { Button } from '@/components/ui/button';

export default function AiNotConfigured({ compact = false }) {
  return (
    <div className="rounded-xl border bg-muted/20 p-4 text-center space-y-2">
      <div className="h-10 w-10 rounded-lg bg-primary/10 flex items-center justify-center mx-auto">
        <Cpu className="h-5 w-5 text-primary" />
      </div>
      <p className="text-sm font-medium">Nenhum provedor de IA ativo</p>
      <p className="text-xs text-muted-foreground max-w-sm mx-auto leading-relaxed">
        Conecte uma IA gratuita (Google AI Studio, Groq ou OpenRouter) ou use a sua própria chave.
        O escritório mantém controle total sobre o provedor e o nível de sigilo enviado.
      </p>
      <Button asChild size="sm" className={compact ? 'mt-1' : 'mt-2'}>
        <Link to="/ai-settings">
          Conectar sua IA (Gratuita ou Própria) <ArrowRight className="h-3.5 w-3.5 ml-1.5" />
        </Link>
      </Button>
    </div>
  );
}
