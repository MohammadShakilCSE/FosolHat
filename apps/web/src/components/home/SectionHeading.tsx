/** The small label and big serif title at the top of every landing page section. */
export function SectionHeading({ eyebrow, title, text }: { eyebrow: string; title: string; text?: string }) {
  return (
    <div className="mb-10 max-w-2xl">
      <p className="flex items-center gap-2 text-xs font-semibold tracking-widest text-primary uppercase">
        <span className="size-1.5 rounded-full bg-accent" />
        {eyebrow}
      </p>
      <h2 className="mt-3 font-display text-3xl leading-tight font-bold text-primary-dark sm:text-4xl">{title}</h2>
      {text && <p className="mt-3 text-lg text-text-secondary">{text}</p>}
    </div>
  );
}
