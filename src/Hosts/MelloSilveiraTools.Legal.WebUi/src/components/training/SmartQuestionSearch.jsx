import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Card, CardContent } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { Search, Sparkles, ChevronRight, Target, Loader2 } from 'lucide-react';
import { useAiProvider } from '@/hooks/useAiProvider';

/**
 * Busca de questões em duas camadas:
 * 1. Textual local (padrão, gratuita e sempre disponível) por palavra-chave,
 *    disciplina e tópico.
 * 2. Semântica opcional, apenas quando o escritório configurou o provedor
 *    próprio (BYOK) — executada no aiGateway, nunca na IA nativa da plataforma.
 */
export default function SmartQuestionSearch() {
  const navigate = useNavigate();
  const [query, setQuery] = useState('');
  const [results, setResults] = useState(null);
  const [expandedTerms, setExpandedTerms] = useState([]);

  const { config: aiConfig } = useAiProvider();
  const aiEnabled = Boolean(aiConfig?.configured);

  const { data: allQuestions = [], isLoading: isLoadingQuestions } = useQuery({
    queryKey: ['smart-search-questions'],
    queryFn: () => apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500),
  });

  const haystackOf = (question) => [
    question.statement,
    question.subject,
    question.topic,
    question.explanation,
    question.banca,
  ].filter(Boolean).join(' ').toLowerCase();

  const localMatches = (term) => {
    const tokens = term.toLowerCase().split(/\s+/).filter(token => token.length > 1);
    if (!tokens.length) return [];
    return allQuestions.filter(question => {
      const haystack = haystackOf(question);
      return tokens.some(token => haystack.includes(token));
    });
  };

  const semanticSearch = useMutation({
    mutationFn: async (term) => {
      const response = await apiClient.functions.invoke('aiGateway', {
        task_type: 'question_search',
        query: term,
      });
      const data = response.data || {};
      if (!data.ok) throw new Error(data.error || 'A busca semântica não está disponível.');
      return data.terms || [term];
    },
    onSuccess: (terms) => {
      setExpandedTerms(terms);
      const lowerTerms = terms.map(term => term.toLowerCase());
      const matched = allQuestions.filter(question => {
        const haystack = haystackOf(question);
        return lowerTerms.some(term => haystack.includes(term));
      });
      setResults(matched);
    },
  });

  const handleSearch = (e) => {
    e.preventDefault();
    if (!query.trim() || allQuestions.length === 0) return;
    setExpandedTerms([]);
    setResults(localMatches(query.trim()));
  };

  const handleSemanticSearch = () => {
    if (!query.trim() || allQuestions.length === 0) return;
    semanticSearch.mutate(query.trim());
  };

  const startSessionWithResults = (questionIds) => {
    if (!questionIds.length) return;
    navigate(`/training/session?qids=${questionIds.join(',')}`);
  };

  const isBusy = semanticSearch.isPending;

  return (
    <Card className="border-primary/20 bg-gradient-to-br from-primary/5 to-transparent">
      <CardContent className="p-5">
        <div className="flex items-center gap-2 mb-3">
          <div className="h-8 w-8 rounded-lg bg-primary/10 flex items-center justify-center">
            <Search className="h-4 w-4 text-primary" />
          </div>
          <div>
            <h3 className="font-heading font-semibold text-sm">Busca de Questões</h3>
            <p className="text-xs text-muted-foreground">Busque por tema, disciplina ou tópico no banco de questões</p>
          </div>
        </div>

        <form onSubmit={handleSearch} className="flex gap-2">
          <div className="relative flex-1">
            <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
            <Input
              className="pl-9"
              placeholder="Ex: princípios constitucionais, contrato de adesão..."
              value={query}
              onChange={e => setQuery(e.target.value)}
            />
          </div>
          <Button type="submit" disabled={isBusy || !query.trim() || isLoadingQuestions}>
            <Search className="h-4 w-4 mr-1" /> Buscar
          </Button>
        </form>

        {aiEnabled && (
          <div className="mt-2 flex items-center justify-between gap-2">
            <p className="text-[11px] text-muted-foreground">
              Busca textual sempre disponível. A busca semântica usa o provedor de IA próprio do escritório.
            </p>
            <Button
              type="button"
              size="sm"
              variant="outline"
              onClick={handleSemanticSearch}
              disabled={isBusy || !query.trim() || isLoadingQuestions}
            >
              {isBusy
                ? <><Loader2 className="h-3.5 w-3.5 mr-1 animate-spin" /> Analisando...</>
                : <><Sparkles className="h-3.5 w-3.5 mr-1" /> Busca semântica</>}
            </Button>
          </div>
        )}

        {semanticSearch.isError && (
          <p className="mt-2 text-xs text-destructive">{semanticSearch.error?.message}</p>
        )}

        {expandedTerms.length > 0 && (
          <div className="mt-3">
            <p className="text-xs text-muted-foreground mb-1.5">Termos relacionados:</p>
            <div className="flex flex-wrap gap-1.5">
              {expandedTerms.map(term => (
                <span key={term} className="text-[11px] px-2 py-0.5 bg-primary/10 text-primary rounded-full">
                  {term}
                </span>
              ))}
            </div>
          </div>
        )}

        {isBusy && (
          <div className="mt-4 space-y-2">
            {[...Array(3)].map((_, i) => <Skeleton key={i} className="h-16 rounded-lg" />)}
          </div>
        )}

        {results !== null && !isBusy && (
          <div className="mt-4">
            {results.length === 0 ? (
              <div className="py-6 text-center">
                <Target className="h-8 w-8 text-muted-foreground/20 mx-auto mb-2" />
                <p className="text-sm text-muted-foreground">Nenhuma questão encontrada para "{query}"</p>
              </div>
            ) : (
              <>
                <div className="flex items-center justify-between mb-2">
                  <p className="text-xs font-medium text-muted-foreground">
                    {results.length} questão(ões) encontrada(s)
                  </p>
                  <Button
                    size="sm"
                    onClick={() => startSessionWithResults(results.slice(0, 10).map(q => q.id))}
                  >
                    <Target className="h-3.5 w-3.5 mr-1" /> Treinar com {Math.min(results.length, 10)} questões
                  </Button>
                </div>
                <div className="space-y-2 max-h-64 overflow-y-auto">
                  {results.slice(0, 8).map(q => (
                    <div key={q.id} className="p-3 rounded-lg border bg-card text-xs">
                      <div className="flex items-center gap-2 mb-1 flex-wrap">
                        {q.subject && <Badge variant="outline" className="text-[10px]">{q.subject}</Badge>}
                        {q.difficulty && <Badge variant="outline" className="text-[10px]">{q.difficulty}</Badge>}
                        {q.banca && <span className="text-[10px] text-muted-foreground">{q.banca} {q.year || ''}</span>}
                      </div>
                      <p className="text-muted-foreground line-clamp-2">{q.statement}</p>
                    </div>
                  ))}
                  {results.length > 8 && (
                    <p className="text-xs text-center text-muted-foreground py-1">
                      +{results.length - 8} outras questões
                    </p>
                  )}
                </div>
              </>
            )}
          </div>
        )}
      </CardContent>
    </Card>
  );
}
