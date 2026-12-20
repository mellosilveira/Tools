import { useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '@/lib/AuthContext';

export default function PageNotFound() {
  const location = useLocation();
  const navigate = useNavigate();
  const { user, isAuthenticated } = useAuth();
  const pageName = location.pathname.replace(/^\/+/, '');

  return (
    <div className="min-h-screen flex items-center justify-center p-6 bg-background">
      <div className="max-w-md w-full">
        <div className="text-center space-y-6">
          <div className="space-y-2">
            <h1 className="text-7xl font-light text-muted-foreground/40">404</h1>
            <div className="h-0.5 w-16 bg-border mx-auto"></div>
          </div>

          <div className="space-y-3">
            <h2 className="text-2xl font-medium text-foreground">
              Página não encontrada
            </h2>
            <p className="text-muted-foreground leading-relaxed">
              A rota <span className="font-medium text-foreground">"{pageName}"</span> não existe nesta aplicação.
            </p>
          </div>

          {isAuthenticated && user?.role === 'admin' && (
            <div className="mt-8 p-4 bg-muted rounded-lg border border-border">
              <p className="text-xs text-muted-foreground text-left">
                Nota administrativa: verifique se o módulo correspondente está habilitado em <code className="font-mono">/api/v1/auth/public-config</code>.
              </p>
            </div>
          )}

          <div className="pt-6">
            <button
              onClick={() => navigate('/')}
              className="inline-flex items-center px-4 py-2 text-sm font-medium text-foreground bg-card border border-border rounded-lg hover:bg-accent transition-colors duration-200"
            >
              Voltar ao início
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
