import React from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight } from 'lucide-react';

export default function FeatureCard({ icon: Icon, title, description, to }) {
  return (
    <Link
      to={to}
      className="group flex flex-col gap-3 rounded-xl border border-border/60 bg-card p-5 transition-all duration-300 hover:-translate-y-0.5 hover:border-primary/30 hover:shadow-lg hover:shadow-primary/5"
    >
      <div className="flex items-start justify-between gap-3">
        <div className="h-10 w-10 rounded-lg bg-primary/5 flex items-center justify-center group-hover:bg-primary/10 transition-colors">
          <Icon className="h-5 w-5 text-primary/70" />
        </div>
        <ArrowRight className="h-4 w-4 text-muted-foreground/40 group-hover:text-primary transition-colors" />
      </div>
      <div className="flex-1">
        <h3 className="font-heading font-semibold text-sm text-foreground">{title}</h3>
        <p className="text-xs text-muted-foreground leading-relaxed mt-1">{description}</p>
      </div>
      <span className="text-[11px] font-medium text-primary/80 group-hover:text-primary">
        Explorar recurso
      </span>
    </Link>
  );
}
