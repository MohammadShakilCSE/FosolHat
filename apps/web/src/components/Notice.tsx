/** A quiet box for "nothing here yet" and "couldn't load" messages. */
export function Notice({ text }: { text: string }) {
  return <p className="rounded-lg border border-border bg-surface-secondary p-5 text-text-secondary">{text}</p>;
}
