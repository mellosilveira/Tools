import React from 'react';
import { Badge } from '@/components/ui/badge';
import { Shield, ShieldAlert, ShieldCheck, Eye } from 'lucide-react';
import { cn } from '@/lib/utils';

const config = {
  público: { icon: Eye, className: 'bg-emerald-500/10 text-emerald-600 border-emerald-500/20' },
  interno: { icon: ShieldCheck, className: 'bg-blue-500/10 text-blue-600 border-blue-500/20' },
  confidencial: { icon: Shield, className: 'bg-amber-500/10 text-amber-600 border-amber-500/20' },
  restrito: { icon: ShieldAlert, className: 'bg-red-500/10 text-red-600 border-red-500/20' },
};

export default function ConfidentialityBadge({ level }) {
  const { icon: Icon, className } = config[level] || config.interno;
  return (
    <Badge variant="outline" className={cn('gap-1 font-medium text-xs border', className)}>
      <Icon className="h-3 w-3" />
      {level?.charAt(0).toUpperCase() + level?.slice(1)}
    </Badge>
  );
}
