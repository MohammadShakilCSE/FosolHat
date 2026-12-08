/** A quiet grey box for "nothing here yet" and "couldn't load" messages. */
export function Notice({ text }: { text: string }) {
  return <p className="rounded-2xl border border-stone-200 bg-stone-50 p-5 text-stone-600">{text}</p>;
}
