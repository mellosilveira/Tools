import React, { useState, useEffect } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Plus, Trash2 } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';

const difficultyOptions = [
  { value: 'fácil', label: 'Fácil' }, { value: 'médio', label: 'Médio' }, { value: 'difícil', label: 'Difícil' },
];
const LETTERS = ['A', 'B', 'C', 'D', 'E'];

const emptyOption = (letter) => ({ letter, text: '', is_correct: false });

export default function QuestionForm({ question, exams, onSuccess, onCancel }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();

  const [form, setForm] = useState({
    exam_contest_id: question?.exam_contest_id || '',
    banca: question?.banca || '',
    year: question?.year?.toString() || '',
    subject: question?.subject || '',
    topic: question?.topic || '',
    question_type: question?.question_type || 'objetiva',
    statement: question?.statement || '',
    difficulty: question?.difficulty || 'médio',
    explanation: question?.explanation || '',
    is_active: question?.is_active ?? true,
  });

  // Objetiva options state
  const [options, setOptions] = useState([
    emptyOption('A'), emptyOption('B'), emptyOption('C'), emptyOption('D'), emptyOption('E'),
  ]);
  // Discursiva answer key state
  const [answerKey, setAnswerKey] = useState({ expected_answer: '', keywords: '', max_score: 10, notes: '' });

  // Load existing options/answers if editing
  const { data: existingOptions = [] } = useQuery({
    queryKey: ['options', question?.id],
    queryFn: () => apiClient.entities.QuestionOption.filter({ question_id: question.id }),
    enabled: !!question?.id && question?.question_type === 'objetiva',
  });
  const { data: existingAnswers = [] } = useQuery({
    queryKey: ['answer-key', question?.id],
    queryFn: () => apiClient.entities.QuestionAnswer.filter({ question_id: question.id }),
    enabled: !!question?.id && question?.question_type === 'discursiva',
  });

  useEffect(() => {
    if (existingOptions.length > 0) {
      const opts = LETTERS.map(l => {
        const found = existingOptions.find(o => o.letter === l);
        return found ? { letter: l, text: found.text, is_correct: found.is_correct, id: found.id } : emptyOption(l);
      });
      setOptions(opts);
    }
  }, [existingOptions]);

  useEffect(() => {
    if (existingAnswers[0]) {
      const a = existingAnswers[0];
      setAnswerKey({
        expected_answer: a.expected_answer || '',
        keywords: a.keywords?.join(', ') || '',
        max_score: a.max_score || 10,
        notes: a.notes || '',
        id: a.id,
      });
    }
  }, [existingAnswers]);

  const saveMutation = useMutation({
    mutationFn: async (data) => {
      const { options: _, answerKey: __, ...questionData } = data;

      // Save exam_name copy
      if (questionData.exam_contest_id) {
        const exam = exams.find(e => e.id === questionData.exam_contest_id);
        if (exam) questionData.exam_name = exam.name;
      }

      let savedQuestion;
      if (question?.id) {
        savedQuestion = await apiClient.entities.Question.update(question.id, questionData);
        savedQuestion = { ...question, ...questionData };
      } else {
        savedQuestion = await apiClient.entities.Question.create({ ...questionData, company_id: currentUser?.company_id || '' });
      }

      const qId = savedQuestion.id || question?.id;

      // Save options for objetiva
      if (questionData.question_type === 'objetiva') {
        const existingIds = data.options.filter(o => o.id).map(o => o.id);
        // Delete old options not in current
        if (question?.id) {
          const toDelete = existingOptions.filter(o => !existingIds.includes(o.id));
          await Promise.all(toDelete.map(o => apiClient.entities.QuestionOption.delete(o.id)));
        }
        await Promise.all(data.options.filter(o => o.text.trim()).map(opt => {
          if (opt.id) return apiClient.entities.QuestionOption.update(opt.id, { text: opt.text, is_correct: opt.is_correct });
          return apiClient.entities.QuestionOption.create({ question_id: qId, letter: opt.letter, text: opt.text, is_correct: opt.is_correct, company_id: currentUser?.company_id || '' });
        }));
      }

      // Save answer key for discursiva
      if (questionData.question_type === 'discursiva') {
        const akData = {
          question_id: qId,
          expected_answer: data.answerKey.expected_answer,
          keywords: data.answerKey.keywords ? data.answerKey.keywords.split(',').map(k => k.trim()).filter(Boolean) : [],
          max_score: Number(data.answerKey.max_score) || 10,
          notes: data.answerKey.notes,
        };
        if (data.answerKey.id) {
          await apiClient.entities.QuestionAnswer.update(data.answerKey.id, akData);
        } else {
          await apiClient.entities.QuestionAnswer.create({ ...akData, company_id: currentUser?.company_id || '' });
        }
      }
    },
    onSuccess: () => {
      toast.success(question ? 'Questão atualizada' : 'Questão criada');
      onSuccess();
    },
  });

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!form.statement || !form.question_type || !form.subject) {
      toast.error('Preencha os campos obrigatórios (enunciado, tipo, disciplina)');
      return;
    }
    if (form.question_type === 'objetiva') {
      const hasCorrect = options.some(o => o.is_correct && o.text.trim());
      if (!hasCorrect) { toast.error('Marque pelo menos uma alternativa correta'); return; }
      const filled = options.filter(o => o.text.trim());
      if (filled.length < 2) { toast.error('Adicione pelo menos 2 alternativas'); return; }
    }
    if (form.question_type === 'discursiva' && !answerKey.expected_answer.trim()) {
      toast.error('Adicione a resposta esperada');
      return;
    }
    saveMutation.mutate({ ...form, year: form.year ? Number(form.year) : undefined, options, answerKey });
  };

  const f = (k, v) => setForm(prev => ({ ...prev, [k]: v }));

  const setCorrect = (letter) => {
    setOptions(prev => prev.map(o => ({ ...o, is_correct: o.letter === letter })));
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-4 mt-2">
      {/* Meta */}
      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-1.5 col-span-2">
          <Label>Prova / Concurso</Label>
          <Select value={form.exam_contest_id} onValueChange={v => f('exam_contest_id', v)}>
            <SelectTrigger><SelectValue placeholder="Selecione (opcional)" /></SelectTrigger>
            <SelectContent>
              {exams.map(e => <SelectItem key={e.id} value={e.id}>{e.name}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label>Disciplina *</Label>
          <Input value={form.subject} onChange={e => f('subject', e.target.value)} placeholder="Ex: Direito Civil" />
        </div>
        <div className="space-y-1.5">
          <Label>Tópico</Label>
          <Input value={form.topic} onChange={e => f('topic', e.target.value)} placeholder="Ex: Contratos" />
        </div>
        <div className="space-y-1.5">
          <Label>Banca</Label>
          <Input value={form.banca} onChange={e => f('banca', e.target.value)} placeholder="CESPE, FCC..." />
        </div>
        <div className="space-y-1.5">
          <Label>Ano</Label>
          <Input type="number" value={form.year} onChange={e => f('year', e.target.value)} placeholder="2024" />
        </div>
      </div>

      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-1.5">
          <Label>Tipo *</Label>
          <Select value={form.question_type} onValueChange={v => f('question_type', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              <SelectItem value="objetiva">Objetiva</SelectItem>
              <SelectItem value="discursiva">Discursiva</SelectItem>
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label>Dificuldade</Label>
          <Select value={form.difficulty} onValueChange={v => f('difficulty', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>{difficultyOptions.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
          </Select>
        </div>
      </div>

      <div className="space-y-1.5">
        <Label>Enunciado *</Label>
        <textarea
          value={form.statement}
          onChange={e => f('statement', e.target.value)}
          placeholder="Digite o enunciado da questão..."
          className="w-full min-h-24 p-2.5 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring"
        />
      </div>

      {/* Objetiva options */}
      {form.question_type === 'objetiva' && (
        <div className="space-y-2">
          <Label>Alternativas (marque o gabarito)</Label>
          {options.map((opt, idx) => (
            <div key={opt.letter} className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => setCorrect(opt.letter)}
                className={`flex-shrink-0 h-7 w-7 rounded-full border-2 text-xs font-bold transition-colors ${
                  opt.is_correct ? 'border-green-500 bg-green-500 text-white' : 'border-muted-foreground/30 text-muted-foreground hover:border-primary/40'
                }`}
              >
                {opt.letter}
              </button>
              <Input
                value={opt.text}
                onChange={e => setOptions(prev => prev.map(o => o.letter === opt.letter ? { ...o, text: e.target.value } : o))}
                placeholder={`Alternativa ${opt.letter}`}
                className="h-8 text-sm"
              />
            </div>
          ))}
          <p className="text-[11px] text-muted-foreground">Clique na letra para marcar como gabarito correto</p>
        </div>
      )}

      {/* Discursiva answer key */}
      {form.question_type === 'discursiva' && (
        <div className="space-y-3 p-4 bg-blue-50/50 rounded-lg border border-blue-100">
          <p className="text-sm font-semibold text-blue-800">Gabarito / Resposta Esperada</p>
          <div className="space-y-1.5">
            <Label>Resposta esperada *</Label>
            <textarea
              value={answerKey.expected_answer}
              onChange={e => setAnswerKey(prev => ({ ...prev, expected_answer: e.target.value }))}
              placeholder="Descreva os elementos esperados na resposta..."
              className="w-full min-h-20 p-2.5 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring"
            />
          </div>
          <div className="space-y-1.5">
            <Label>Palavras-chave (separadas por vírgula)</Label>
            <Input
              value={answerKey.keywords}
              onChange={e => setAnswerKey(prev => ({ ...prev, keywords: e.target.value }))}
              placeholder="princípio da legalidade, art. 5º, CF/88..."
            />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div className="space-y-1.5">
              <Label>Pontuação máxima</Label>
              <Input type="number" value={answerKey.max_score} onChange={e => setAnswerKey(prev => ({ ...prev, max_score: e.target.value }))} />
            </div>
            <div className="space-y-1.5">
              <Label>Observações</Label>
              <Input value={answerKey.notes} onChange={e => setAnswerKey(prev => ({ ...prev, notes: e.target.value }))} placeholder="Critérios de correção..." />
            </div>
          </div>
        </div>
      )}

      <div className="space-y-1.5">
        <Label>Comentário / Explicação (opcional)</Label>
        <textarea
          value={form.explanation}
          onChange={e => f('explanation', e.target.value)}
          placeholder="Explique o raciocínio por trás do gabarito..."
          className="w-full min-h-16 p-2.5 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring"
        />
      </div>

      <div className="flex justify-end gap-2 pt-2">
        <Button type="button" variant="outline" onClick={onCancel}>Cancelar</Button>
        <Button type="submit" disabled={saveMutation.isPending}>
          {saveMutation.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
          {question ? 'Salvar' : 'Criar Questão'}
        </Button>
      </div>
    </form>
  );
}
