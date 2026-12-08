/** A soft green box for "nothing here yet" and "couldn't load" messages. */
export function Notice({ text }: { text: string }) {
  return <p className="rounded-2xl bg-leaf-50 p-5 text-leaf-900">{text}</p>;
}
