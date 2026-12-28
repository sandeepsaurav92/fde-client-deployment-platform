import { useEffect, useRef, useState, type FormEvent } from 'react';
import { api, type Citation } from '../api/client';
import { PageHeader } from '../components/ui';

interface Msg {
  id: number; role: 'user' | 'assistant' | 'error';
  text: string; citations?: Citation[];
}

const SUGGESTIONS = [
  'Which dataset has the lowest quality score, and why?',
  'How many records were rejected in the latest run?',
  'What are the most common data quality issues?',
  'Summarise the current state of this client deployment.',
];

export default function AssistantPage() {
  const [messages, setMessages] = useState<Msg[]>([]);
  const [input, setInput] = useState('');
  const [busy, setBusy] = useState(false);
  const [slow, setSlow] = useState(false);
  const scrollRef = useRef<HTMLDivElement>(null);
  const idRef = useRef(0);

  useEffect(() => {
    scrollRef.current?.scrollTo({ top: scrollRef.current.scrollHeight, behavior: 'smooth' });
  }, [messages, busy]);

  async function ask(question: string) {
    const q = question.trim();
    if (!q || busy) return;
    setInput(''); setBusy(true); setSlow(false);
    setMessages((m) => [...m, { id: ++idRef.current, role: 'user', text: q }]);
    const t = setTimeout(() => setSlow(true), 6000);
    try {
      const { answer, citations } = await api.ask(q);
      setMessages((m) => [...m, {
        id: ++idRef.current, role: 'assistant',
        text: answer || 'The assistant returned an empty answer.',
        citations,
      }]);
    } catch (err) {
      setMessages((m) => [...m, {
        id: ++idRef.current, role: 'error',
        text: err instanceof Error ? err.message : 'The assistant could not answer. Please retry.',
      }]);
    } finally {
      clearTimeout(t); setBusy(false); setSlow(false);
    }
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    void ask(input);
  }

  return (
    <>
      <PageHeader
        title="AI Assistant"
        subtitle="Ask about this client deployment — answers are grounded in the ingested data and cite their sources."
      />
      <div className="card chat-card">
        <div className="chat-scroll" ref={scrollRef}>
          {messages.length === 0 && (
            <div style={{ margin: 'auto', textAlign: 'center', maxWidth: 560 }}>
              <div className="brand-mark" style={{ margin: '0 auto 14px', width: 52, height: 52, fontSize: '1.4rem' }}>✦</div>
              <h2>Ask the deployment assistant</h2>
              <p className="muted">
                It answers from the ingested datasets, quality reports and run
                history — with citations you can verify.
              </p>
              <div className="suggestions" style={{ justifyContent: 'center', marginTop: 16 }}>
                {SUGGESTIONS.map((s) => (
                  <button key={s} className="chip" onClick={() => void ask(s)}>{s}</button>
                ))}
              </div>
            </div>
          )}
          {messages.map((m) => (
            <div key={m.id} className={`msg msg-${m.role}`}>
              {m.text}
              {m.citations && m.citations.length > 0 && (
                <div className="citations">
                  {m.citations.map((c, i) => (
                    <div className="citation" key={i}>
                      <div className="citation-head">
                        <span className="citation-source">[{i + 1}] {c.source}</span>
                        {c.score != null && (
                          <span className="citation-score">
                            {(c.score <= 1 ? c.score * 100 : c.score).toFixed(0)}% match
                          </span>
                        )}
                      </div>
                      <div className="muted">{c.snippet}</div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          ))}
          {busy && (
            <div className="msg msg-assistant">
              <span className="typing" aria-label="Assistant is thinking"><i /><i /><i /></span>
              {slow && (
                <div className="muted small" style={{ marginTop: 8 }}>
                  Still thinking — the backend may be waking up from a cold start
                  (up to a minute on the first request).
                </div>
              )}
            </div>
          )}
        </div>
        <form className="chat-form" onSubmit={submit}>
          <input type="text" value={input} disabled={busy}
            placeholder="Ask about datasets, quality issues, or pipeline runs…"
            aria-label="Ask the assistant"
            onChange={(e) => setInput(e.target.value)} />
          <button className="btn btn-primary" type="submit" disabled={busy || !input.trim()}>
            {busy ? 'Asking…' : 'Ask'}
          </button>
        </form>
      </div>
    </>
  );
}
