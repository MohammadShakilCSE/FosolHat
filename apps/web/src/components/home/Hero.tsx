import { getTranslations } from "next-intl/server";
import { Container } from "@/components/Container";
import { Icon } from "@/components/icons";
import { Link } from "@/i18n/navigation";

/**
 * The top of the landing page. Left: the promise, with part of the headline in a lighter green, and two buttons.
 * Right: a green "field" panel with small cards showing the key moments of a week.
 */
export async function Hero() {
  const t = await getTranslations("Home");

  return (
    <Container className="py-14 lg:py-20">
      <div className="grid items-center gap-14 lg:grid-cols-2">
        <div>
          <p className="inline-flex items-center gap-2 rounded-full bg-primary-light px-3.5 py-1.5 text-xs font-semibold tracking-widest text-primary-dark uppercase">
            <span className="size-2 rounded-full bg-accent" />
            {t("eyebrow")}
          </p>

          <h1 className="mt-6 font-display text-5xl leading-[1.1] font-bold text-primary-dark sm:text-6xl">
            {t("heroTitleLead")} <span className="text-primary-bright">{t("heroTitleHighlight")}</span>
          </h1>

          <p className="mt-6 max-w-lg text-lg text-text-secondary">{t("heroText")}</p>

          <div className="mt-9 flex flex-col gap-3 sm:flex-row">
            <Link
              href="/#this-week"
              className="inline-flex items-center justify-center rounded-full bg-primary-dark px-7 py-3.5 font-semibold text-text-on-primary shadow-sm transition-colors duration-200 hover:bg-primary"
            >
              {t("ctaThisWeek")}
            </Link>
            <Link
              href="/#how-it-works"
              className="inline-flex items-center justify-center gap-2 rounded-full border border-primary-dark/40 px-7 py-3.5 font-semibold text-primary-dark transition-colors duration-200 hover:border-primary-dark hover:bg-surface"
            >
              {t("ctaHowItWorks")}
              <Icon name="arrowRight" className="size-4" />
            </Link>
          </div>
        </div>

        <FieldPanel />
      </div>
    </Container>
  );
}

/** The green panel with the drawn field and three floating cards. Only for looks; the texts come from the "typical week". */
async function FieldPanel() {
  const t = await getTranslations("Home");

  return (
    <div className="relative mx-auto w-full max-w-md lg:mr-0">
      <div className="relative aspect-square overflow-hidden rounded-lg bg-primary shadow-md">
        <FieldDrawing />
      </div>

      {/* Card 1: when orders close */}
      <div className="absolute -top-6 right-6 rounded-md bg-surface px-4 py-3 shadow-md sm:right-10">
        <p className="text-[11px] font-semibold tracking-widest text-text-secondary uppercase">{t("weekDay2")}</p>
        <p className="font-display text-lg font-bold text-primary-dark">{t("weekText2")}</p>
        <div className="mt-1.5 flex gap-1">
          <span className="size-2 rounded-full bg-accent" />
          <span className="size-2 rounded-full bg-accent" />
          <span className="size-2 rounded-full bg-accent" />
          <span className="size-2 rounded-full bg-primary-light" />
        </div>
      </div>

      {/* Card 2: harvest day */}
      <div className="absolute top-[46%] left-3 min-w-44 rounded-md bg-surface px-4 py-3 shadow-md sm:top-[34%] sm:-left-12">
        <p className="text-[11px] font-semibold tracking-widest text-text-secondary uppercase">{t("weekDay3")}</p>
        <p className="font-display text-lg font-bold text-primary-dark">{t("weekText3")}</p>
        <div className="mt-2 h-1.5 rounded-full bg-primary-light">
          <div className="h-1.5 w-3/4 rounded-full bg-primary" />
        </div>
      </div>

      {/* Card 3: delivery day */}
      <div className="absolute right-3 bottom-4 rounded-md bg-surface px-4 py-3 shadow-md sm:-right-8 sm:bottom-14">
        <p className="text-[11px] font-semibold tracking-widest text-text-secondary uppercase">{t("weekDay4")}</p>
        <p className="flex items-center gap-2 font-display text-lg font-bold text-accent-dark">
          <Icon name="truck" className="size-5" />
          {t("weekText4")}
        </p>
      </div>
    </div>
  );
}

/** A simple drawing of a field: a grid, rows of crops, two hills and a gold target in the middle. */
function FieldDrawing() {
  const rows = [0, 1, 2, 3, 4, 5, 6];

  return (
    <svg viewBox="0 0 400 400" className="absolute inset-0 size-full" aria-hidden="true">
      <g className="stroke-primary-light/15" strokeWidth="1">
        <path d="M133 0v400M266 0v400M0 133h400M0 266h400" />
      </g>
      <g className="fill-primary-dark/70">
        <ellipse cx="80" cy="420" rx="230" ry="150" />
      </g>
      <g className="fill-primary-hover/80">
        <ellipse cx="360" cy="440" rx="200" ry="140" />
      </g>
      <g className="stroke-primary-light/40" strokeWidth="1.2" fill="none">
        {rows.map((row) => (
          <path key={row} d={`M40 ${255 + row * 18} C 140 ${235 + row * 18}, 260 ${245 + row * 18}, 380 ${228 + row * 18}`} />
        ))}
      </g>
      <g className="stroke-accent" fill="none">
        <circle cx="200" cy="150" r="52" strokeWidth="1" strokeOpacity="0.35" />
        <circle cx="200" cy="150" r="32" strokeWidth="1.5" strokeOpacity="0.7" />
        <path d="M200 125v14M200 161v14M175 150h14M211 150h14" strokeWidth="1.5" />
      </g>
      <circle cx="200" cy="150" r="6" className="fill-accent" />
    </svg>
  );
}
