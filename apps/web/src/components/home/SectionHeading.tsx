/** The small label and big title at the top of every landing page section. */
export function SectionHeading({ eyebrow, title, text }: { eyebrow: string; title: string; text?: string }) {
  return (
    <div className="mb-8 max-w-2xl">
      <p className="text-sm font-semibold tracking-widest text-primary-hover uppercase">{eyebrow}</p>
      <h2 className="mt-2 text-3xl leading-tight font-bold text-text-primary sm:text-4xl">{title}</h2>
      {text && <p className="mt-3 text-lg text-text-secondary">{text}</p>}
    </div>
  );
}
