import React from 'react';
import { BookOpen, ShieldCheck, Sparkles } from 'lucide-react';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Skeleton } from '@/components/ui/skeleton';
import FeatureCard from '@/components/about/FeatureCard';
import { ABOUT_SECTIONS } from '@/components/about/aboutSections';

export default function About() {
  const access = useAccessControl();

  const sections = ABOUT_SECTIONS
    .filter(section => {
      if (section.requires === 'professional') return access.canAccessProfessional;
      if (section.requires === 'study') return access.canAccessStudy;
      return true;
    })
    .map(section => ({
      ...section,
      items: section.items.filter(item => !item.permission || access[item.permission]),
    }))
    .filter(section => section.items.length > 0);

  const totalFeatures = sections.reduce((sum, s) => sum + s.items.length, 0);

  if (access.isLoading) {
    return (
      <div className="max-w-5xl mx-auto space-y-6">
        <Skeleton className="h-40 rounded-2xl" />
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
          {[...Array(6)].map((_, i) => <Skeleton key={i} className="h-40 rounded-xl" />)}
        </div>
      </div>
    );
  }

  return (
    <div className="max-w-5xl mx-auto space-y-8">
      {/* Hero */}
      <div className="relative overflow-hidden rounded-2xl border border-primary/15 bg-gradient-to-br from-primary/8 via-card to-accent/5 p-6 md:p-8">
        <div className="absolute -top-16 -right-10 h-48 w-48 rounded-full bg-primary/10 blur-3xl pointer-events-none" />
        <div className="relative space-y-3">
          <div className="inline-flex items-center gap-2 rounded-full bg-primary/10 px-3 py-1 text-[11px] font-semibold text-primary">
            <Sparkles className="h-3 w-3" /> Guia rápido
          </div>
          <h1 className="font-heading text-2xl md:text-3xl font-bold text-foreground">
            Sobre a plataforma
          </h1>
          <p className="text-sm text-muted-foreground max-w-2xl leading-relaxed">
            Um só ambiente para gerir clientes, processos, prazos e o cofre de documentos do escritório,
            com isolamento por empresa e auditoria de cada acesso — e um segundo ambiente de estudos e
            jogos quando habilitado. Abaixo, cada funcionalidade em resumo — toque em qualquer cartão
            para abrir a área completa.
          </p>
          <p className="text-xs text-muted-foreground flex items-center gap-1.5 pt-1">
            <ShieldCheck className="h-3.5 w-3.5 text-primary/70" />
            {totalFeatures} recursos disponíveis para o seu perfil de acesso.
          </p>
        </div>
      </div>

      {/* Sections */}
      {sections.map(section => {
        const SectionIcon = section.icon;
        return (
          <section key={section.id} className="space-y-3">
            <div className="flex items-start gap-3">
              <div className="h-9 w-9 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
                <SectionIcon className="h-5 w-5 text-primary/70" />
              </div>
              <div>
                <h2 className="font-heading text-lg font-semibold text-foreground">{section.title}</h2>
                <p className="text-xs text-muted-foreground">{section.description}</p>
              </div>
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
              {section.items.map((item, idx) => (
                <FeatureCard
                  key={`${item.path}-${idx}`}
                  icon={item.icon}
                  title={item.title}
                  description={item.description}
                  to={item.path}
                />
              ))}
            </div>
          </section>
        );
      })}

      {/* Footer note */}
      <div className="rounded-xl border border-dashed border-border p-5 flex items-start gap-3">
        <BookOpen className="h-4 w-4 text-muted-foreground/60 flex-shrink-0 mt-0.5" />
        <p className="text-xs text-muted-foreground leading-relaxed">
          Alguns recursos só aparecem para quem tem permissão de gestão. Precisa de acesso a
          um item que não está aqui? Fale com o administrador do escritório.
        </p>
      </div>
    </div>
  );
}
