import React from 'react';
import { FileText, FileSignature, Gavel, BookOpen, Bell, Award, Home, Handshake, Scale, CornerUpRight, File } from 'lucide-react';

const icons = {
  contrato: FileSignature,
  procuração: FileText,
  petição: Gavel,
  parecer: BookOpen,
  notificação: Bell,
  certidão: Award,
  escritura: Home,
  acordo: Handshake,
  sentença: Scale,
  recurso: CornerUpRight,
  outro: File,
};

export default function CategoryIcon({ category, className = 'h-4 w-4' }) {
  const Icon = icons[category] || File;
  return <Icon className={className} />;
}
