import React, { useState, useRef } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Card, CardContent } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { UploadCloud, FileJson, CheckCircle, AlertTriangle, Trash2, Loader2, Download } from 'lucide-react';
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import { useAccessControl } from '@/hooks/useAccessControl';

const LETTERS = ['A', 'B', 'C', 'D', 'E'];

const SAMPLE_JSON = JSON.stringify([
  {
    question_number: 1,
    area: "Direito",
    subject: "Direito Constitucional",
    statement: "Sobre os princípios fundamentais da República, é correto afirmar que:",
    options: [
      { "string": "A soberania popular é exercida pelo sufrágio universal e pelo voto direto e secreto." },
      { "string": "A República Federativa do Brasil não busca a integração econômica dos povos da América Latina." },
      { "string": "Todo o poder emana do povo, que o exerce exclusivamente por meio de representantes eleitos." },
      { "string": "A dignidade da pessoa humana é fundamento apenas do Direito Civil." }
    ],
    correct_option: "A",
    explanation: "Art. 1º da CF/88: o sufrágio universal e o voto direto e secreto são formas de exercício da soberania popular."
  }
], null, 2);

function parseOption(opt) {
  if (typeof opt === 'string') return opt;
  if (opt && typeof opt === 'object') return opt.string || Object.values(opt)[0] || '';
  return '';
}

function normalizeText(text) {
  return (text || '')
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/\s+/g, ' ')
    .trim();
}

function validateQuestion(q, idx) {
  const errors = [];
  if (!q.statement || typeof q.statement !== 'string' || !q.statement.trim())
    errors.push('enunciado (statement) ausente ou vazio');
  if (!q.subject || typeof q.subject !== 'string' || !q.subject.trim())
    errors.push('disciplina (subject) ausente ou vazia');
  if (!Array.isArray(q.options) || q.options.length < 2)
    errors.push('alternativas (options) devem ter pelo menos 2 itens');
  if (!q.correct_option || typeof q.correct_option !== 'string')
    errors.push('gabarito (correct_option) ausente');
  if (q.correct_option) {
    const correctLetter = q.correct_option.trim().toUpperCase();
    const validLetters = q.options ? q.options.map((_, idx) => LETTERS[idx] || String(idx)) : [];
    if (!validLetters.includes(correctLetter))
      errors.push(`gabarito (correct_option) deve ser uma letra válida (A-${validLetters[validLetters.length - 1] || 'E'}), recebido: "${q.correct_option}"`);
  }
  if (Array.isArray(q.options) && q.options.length > 5)
    errors.push('máximo de 5 alternativas excedido');
  return errors;
}

function mapQuestion(q) {
  const optionTexts = (q.options || []).map(parseOption);
  const correctLetter = (q.correct_option || '').trim().toUpperCase();
  const options = optionTexts.map((text, idx) => ({
    letter: LETTERS[idx] || String(idx),
    text,
    is_correct: (LETTERS[idx] || String(idx)) === correctLetter,
  }));
  return {
    subject: q.subject?.trim() || '',
    topic: q.area?.trim() || '',
    question_type: 'objetiva',
    statement: q.statement?.trim() || '',
    difficulty: 'médio',
    explanation: q.explanation?.trim() || '',
    is_active: true,
    options,
  };
}

export default function JsonImport() {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const fileRef = useRef(null);
  const [parsedQuestions, setParsedQuestions] = useState(null);
  const [errors, setErrors] = useState([]);
  const [examId, setExamId] = useState('');
  const [pasteText, setPasteText] = useState('');

  const { data: exams = [], isLoading: examsLoading } = useQuery({
    queryKey: ['all-exams-admin'],
    queryFn: () => apiClient.entities.ExamContest.list('-created_date', 200),
  });

  const handleParse = (rawText) => {
    setErrors([]);
    setParsedQuestions(null);

    let data;
    try {
      data = JSON.parse(rawText);
    } catch (e) {
      toast.error('JSON inválido: verifique a formatação');
      setErrors([{ question: 'Geral', errors: ['JSON mal formatado: ' + e.message] }]);
      return;
    }

    if (!Array.isArray(data)) {
      // Single object — wrap in array
      data = [data];
    }

    const validationErrors = [];
    const mapped = [];
    const seenIndices = new Map();

    data.forEach((q, idx) => {
      const qErrors = validateQuestion(q, idx);
      if (qErrors.length > 0) {
        validationErrors.push({
          question: `Questão ${q.question_number || idx + 1}`,
          errors: qErrors,
        });
        return;
      }
      const mappedQ = { ...mapQuestion(q), _question_number: q.question_number || idx + 1 };
      const norm = normalizeText(mappedQ.statement);
      if (seenIndices.has(norm)) {
        // Replace the earlier occurrence with this one (last wins)
        mapped[seenIndices.get(norm)] = mappedQ;
      } else {
        seenIndices.set(norm, mapped.length);
        mapped.push(mappedQ);
      }
    });

    setErrors(validationErrors);
    setParsedQuestions(mapped);

    if (validationErrors.length > 0 && mapped.length === 0) {
      toast.error(`${validationErrors.length} questão(ões) com erro de validação`);
    } else if (validationErrors.length > 0) {
      toast.warning(`${mapped.length} válida(s), ${validationErrors.length} com erro`);
    } else {
      toast.success(`${mapped.length} questão(ões) prontas para revisão`);
    }
  };

  const handleFile = (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    if (!file.name.endsWith('.json')) {
      toast.error('Selecione um arquivo .json');
      return;
    }
    const reader = new FileReader();
    reader.onload = (ev) => {
      const text = ev.target.result;
      setPasteText(text);
      handleParse(text);
    };
    reader.onerror = () => toast.error('Erro ao ler o arquivo');
    reader.readAsText(file);
  };

  const handlePasteParse = () => {
    if (!pasteText.trim()) {
      toast.error('Cole o JSON ou selecione um arquivo');
      return;
    }
    handleParse(pasteText);
  };

  const removeQuestion = (idx) => {
    setParsedQuestions(prev => prev.filter((_, i) => i !== idx));
  };

  const updateQuestion = (idx, field, value) => {
    setParsedQuestions(prev => prev.map((q, i) => i === idx ? { ...q, [field]: value } : q));
  };

  const updateOption = (qIdx, oIdx, value) => {
    setParsedQuestions(prev => prev.map((q, i) => {
      if (i !== qIdx) return q;
      const options = q.options.map((o, j) => j === oIdx ? { ...o, text: value } : o);
      return { ...q, options };
    }));
  };

  const setCorrectOption = (qIdx, oIdx) => {
    setParsedQuestions(prev => prev.map((q, i) => {
      if (i !== qIdx) return q;
      const options = q.options.map((o, j) => ({ ...o, is_correct: j === oIdx }));
      return { ...q, options };
    }));
  };

  const saveMutation = useMutation({
    mutationFn: async (questions) => {
      const exam = exams.find(e => e.id === examId);
      const results = { success: 0, updated: 0, failed: 0 };

      // Fetch existing questions to detect duplicates by normalized statement
      let existingMap = new Map();
      try {
        const existing = examId
          ? await apiClient.entities.Question.filter({ exam_contest_id: examId }, '-created_date', 500)
          : await apiClient.entities.Question.list('-created_date', 500);
        existingMap = new Map(
          existing.map(q => [normalizeText(q.statement || ''), q])
        );
      } catch (e) {
        // Continue even if fetch fails
      }

      const newQuestions = [];
      const toUpdate = [];

      for (const q of questions) {
        const norm = normalizeText(q.statement);
        if (existingMap.has(norm)) {
          toUpdate.push({ incoming: q, existing: existingMap.get(norm) });
        } else {
          existingMap.set(norm, true);
          newQuestions.push(q);
        }
      }

      // Update existing questions (fields + options)
      for (const { incoming, existing } of toUpdate) {
        try {
          const { options, _question_number, ...questionData } = incoming;
          if (examId) {
            questionData.exam_contest_id = examId;
            questionData.exam_name = exam?.name || '';
          }
          await apiClient.entities.Question.update(existing.id, questionData);

          // Replace options: delete old ones, create new
          const oldOptions = await apiClient.entities.QuestionOption.filter({ question_id: existing.id });
          for (const old of oldOptions) {
            await apiClient.entities.QuestionOption.delete(old.id);
          }
          const validOptions = options.filter(o => o.text.trim());
          if (validOptions.length > 0) {
            await apiClient.entities.QuestionOption.bulkCreate(
              validOptions.map(opt => ({
                question_id: existing.id,
                letter: opt.letter,
                text: opt.text,
                is_correct: opt.is_correct,
                company_id: currentUser?.company_id || '',
              }))
            );
          }
          results.updated++;
        } catch (e) {
          results.failed++;
        }
      }

      // Create new questions in batches
      const BATCH_SIZE = 20;
      for (let i = 0; i < newQuestions.length; i += BATCH_SIZE) {
        const batch = newQuestions.slice(i, i + BATCH_SIZE);
        const questionPayloads = batch.map(q => {
          const { options: _opts, _question_number, ...questionData } = q;
          if (examId) {
            questionData.exam_contest_id = examId;
            questionData.exam_name = exam?.name || '';
          }
          questionData.company_id = currentUser?.company_id || '';
          return questionData;
        });

        try {
          const createdQuestions = await apiClient.entities.Question.bulkCreate(questionPayloads);
          const optionPayloads = [];
          createdQuestions.forEach((created, idx) => {
            batch[idx].options
              .filter(o => o.text.trim())
              .forEach(opt => {
                optionPayloads.push({
                  question_id: created.id,
                  letter: opt.letter,
                  text: opt.text,
                  is_correct: opt.is_correct,
                  company_id: currentUser?.company_id || '',
                });
              });
          });
          if (optionPayloads.length > 0) {
            await apiClient.entities.QuestionOption.bulkCreate(optionPayloads);
          }
          results.success += batch.length;
        } catch (e) {
          results.failed += batch.length;
        }
      }
      return results;
    },
    onSuccess: (results) => {
      queryClient.invalidateQueries({ queryKey: ['all-questions-admin'] });
      queryClient.invalidateQueries({ queryKey: ['all-questions'] });
      const parts = [`${results.success} importada(s)`];
      if (results.updated > 0) parts.push(`${results.updated} atualizada(s)`);
      if (results.failed > 0) parts.push(`${results.failed} falhou(aram)`);
      if (results.failed > 0) {
        toast.warning(parts.join(', '));
      } else {
        toast.success(parts.join(', '));
      }
      setParsedQuestions(null);
      setPasteText('');
      setErrors([]);
      if (fileRef.current) fileRef.current.value = '';
    },
    onError: () => toast.error('Erro ao salvar questões'),
  });

  const handleSave = () => {
    if (!parsedQuestions || parsedQuestions.length === 0) {
      toast.error('Nenhuma questão válida para salvar');
      return;
    }
    saveMutation.mutate(parsedQuestions);
  };

  const handleDownloadSample = () => {
    const blob = new Blob([SAMPLE_JSON], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'exemplo-questoes.json';
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <div className="space-y-5">
      {/* Upload area */}
      {parsedQuestions === null && (
        <>
          <div className="border-2 border-dashed border-border rounded-2xl p-8 text-center bg-card/50">
            <UploadCloud className="h-12 w-12 text-muted-foreground/30 mx-auto mb-3" />
            <p className="font-semibold text-sm mb-1">Importar questões via JSON</p>
            <p className="text-xs text-muted-foreground mb-5 max-w-md mx-auto">
              Selecione um arquivo .json ou cole o conteúdo abaixo. As questões serão validadas e exibidas para revisão antes do cadastro.
            </p>
            <div className="flex items-center justify-center gap-2 flex-wrap">
              <input ref={fileRef} type="file" accept=".json,application/json" onChange={handleFile} className="hidden" />
              <Button onClick={() => fileRef.current?.click()} variant="outline" className="gap-2">
                <FileJson className="h-4 w-4" /> Selecionar Arquivo
              </Button>
              <Button onClick={handleDownloadSample} variant="ghost" className="gap-2 text-xs">
                <Download className="h-4 w-4" /> Baixar Exemplo
              </Button>
            </div>
          </div>

          {/* Paste area */}
          <div className="space-y-2">
            <Label>Ou cole o JSON aqui:</Label>
            <textarea
              value={pasteText}
              onChange={e => setPasteText(e.target.value)}
              placeholder='[{"question_number": 1, "area": "...", "subject": "...", ...}]'
              className="w-full min-h-32 p-3 text-xs font-mono rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring"
            />
            <Button onClick={handlePasteParse} size="sm" className="gap-2">
              <CheckCircle className="h-4 w-4" /> Validar JSON
            </Button>
          </div>

          {/* Schema reference */}
          <Card>
            <CardContent className="p-4">
              <p className="text-xs font-semibold mb-2 text-muted-foreground">Estrutura esperada:</p>
              <pre className="text-[11px] font-mono bg-muted/50 rounded-lg p-3 overflow-x-auto text-muted-foreground">
{`{
  "question_number": 1,
  "area": "Direito",
  "subject": "Direito Constitucional",
  "statement": "Enunciado da questão...",
  "options": [
    { "string": "Texto da alternativa A" },
    { "string": "Texto da alternativa B" }
  ],
  "correct_option": "A",
  "explanation": "Comentário do gabarito..."
}`}
              </pre>
            </CardContent>
          </Card>
        </>
      )}

      {/* Validation errors */}
      {errors.length > 0 && (
        <div className="bg-red-50 border border-red-200 rounded-xl p-4 space-y-2">
          <div className="flex items-center gap-2 text-red-800 font-semibold text-sm">
            <AlertTriangle className="h-4 w-4" /> Erros de Validação ({errors.length})
          </div>
          {errors.map((err, i) => (
            <div key={i} className="text-xs text-red-700 pl-6">
              <span className="font-medium">{err.question}:</span> {err.errors.join('; ')}
            </div>
          ))}
        </div>
      )}

      {/* Review & edit parsed questions */}
      {parsedQuestions && parsedQuestions.length > 0 && (
        <>
          {/* Exam selector + save bar */}
          <div className="flex flex-wrap items-end justify-between gap-3 bg-card border rounded-xl p-4">
            <div className="space-y-1.5 min-w-48 flex-1">
              <Label>Prova / Concurso (opcional)</Label>
              {examsLoading ? (
                <Skeleton className="h-9 w-full" />
              ) : (
                <Select value={examId} onValueChange={setExamId}>
                  <SelectTrigger><SelectValue placeholder="Associar a uma prova..." /></SelectTrigger>
                  <SelectContent>
                    {exams.map(e => <SelectItem key={e.id} value={e.id}>{e.name}</SelectItem>)}
                  </SelectContent>
                </Select>
              )}
            </div>
            <div className="flex items-center gap-2">
              <Badge variant="secondary" className="gap-1">
                <CheckCircle className="h-3 w-3" /> {parsedQuestions.length} válida(s)
              </Badge>
              <Button onClick={() => { setParsedQuestions(null); setPasteText(''); setErrors([]); }} variant="outline" size="sm">
                Descartar
              </Button>
              <Button onClick={handleSave} disabled={saveMutation.isPending} size="sm" className="gap-2">
                {saveMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle className="h-4 w-4" />}
                Salvar {parsedQuestions.length} Questão(ões)
              </Button>
            </div>
          </div>

          {/* Question cards */}
          <div className="space-y-3">
            {parsedQuestions.map((q, qIdx) => (
              <Card key={qIdx}>
                <CardContent className="p-4 space-y-3">
                  <div className="flex items-center justify-between">
                    <div className="flex items-center gap-2">
                      <span className="h-6 w-6 rounded-full bg-primary/10 text-primary text-xs font-bold flex items-center justify-center">
                        {qIdx + 1}
                      </span>
                      <Badge variant="outline" className="text-[10px]">Objetiva</Badge>
                      {q.topic && <span className="text-[10px] text-muted-foreground">{q.topic} → {q.subject}</span>}
                    </div>
                    <Button variant="ghost" size="icon" className="h-7 w-7 text-destructive hover:text-destructive" onClick={() => removeQuestion(qIdx)}>
                      <Trash2 className="h-3.5 w-3.5" />
                    </Button>
                  </div>

                  <div className="grid grid-cols-2 gap-2">
                    <div className="space-y-1">
                      <Label className="text-[11px]">Disciplina</Label>
                      <Input className="h-8 text-sm" value={q.subject} onChange={e => updateQuestion(qIdx, 'subject', e.target.value)} />
                    </div>
                    <div className="space-y-1">
                      <Label className="text-[11px]">Área</Label>
                      <Input className="h-8 text-sm" value={q.topic} onChange={e => updateQuestion(qIdx, 'topic', e.target.value)} />
                    </div>
                  </div>

                  <div className="space-y-1">
                    <Label className="text-[11px]">Enunciado</Label>
                    <textarea
                      value={q.statement}
                      onChange={e => updateQuestion(qIdx, 'statement', e.target.value)}
                      className="w-full min-h-16 p-2.5 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring"
                    />
                  </div>

                  <div className="space-y-1.5">
                    <Label className="text-[11px]">Alternativas (clique no círculo para marcar o gabarito)</Label>
                    {q.options.map((opt, oIdx) => (
                      <div key={oIdx} className="flex items-center gap-2">
                        <button
                          type="button"
                          onClick={() => setCorrectOption(qIdx, oIdx)}
                          className={cn(
                            'flex-shrink-0 h-7 w-7 rounded-full border-2 text-xs font-bold transition-colors',
                            opt.is_correct ? 'border-green-500 bg-green-500 text-white' : 'border-muted-foreground/30 text-muted-foreground hover:border-primary/40'
                          )}
                        >
                          {opt.letter}
                        </button>
                        <Input
                          className="h-8 text-sm"
                          value={opt.text}
                          onChange={e => updateOption(qIdx, oIdx, e.target.value)}
                        />
                      </div>
                    ))}
                  </div>

                  <div className="space-y-1">
                    <Label className="text-[11px]">Explicação</Label>
                    <textarea
                      value={q.explanation}
                      onChange={e => updateQuestion(qIdx, 'explanation', e.target.value)}
                      className="w-full min-h-12 p-2.5 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring"
                    />
                  </div>
                </CardContent>
              </Card>
            ))}
          </div>
        </>
      )}

      {/* Empty after validation */}
      {parsedQuestions && parsedQuestions.length === 0 && errors.length > 0 && (
        <div className="text-center py-12">
          <AlertTriangle className="h-10 w-10 text-red-400 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground font-medium">Nenhuma questão válida encontrada no JSON</p>
          <Button onClick={() => { setParsedQuestions(null); setErrors([]); }} variant="outline" size="sm" className="mt-4">
            Tentar Novamente
          </Button>
        </div>
      )}
    </div>
  );
}
