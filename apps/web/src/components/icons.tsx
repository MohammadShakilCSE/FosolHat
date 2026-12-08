// Simple line icons for the landing page. Each one draws with currentColor,
// so its colour comes from the text colour class around it (e.g. text-primary-hover).

const iconPaths = {
  sprout: "M12 21v-9m0 0C12 8 9 5 4 5c0 4 3 7 8 7zm0 0c0-4 3-7 8-7 0 4-3 7-8 7z",
  store: "M4 10v10h16V10M3 10l2-6h14l2 6M3 10h18M9 20v-5h6v5",
  home: "M4 11l8-7 8 7M6 9.5V20h12V9.5M10 20v-5h4v5",
  calendar: "M5 5h14v15H5zM5 10h14M9 3v4M15 3v4",
  clipboard: "M9 3h6v3H9zM9 5H6v16h12V5h-3M9 12h6M9 16h4",
  basket: "M4 10h16l-2 10H6zM8 10l3-6M16 10l-3-6M9 14v3M15 14v3",
  truck: "M3 6h11v10H3zM14 9h4l3 4v3h-7M7 19.5a1.5 1.5 0 100-3 1.5 1.5 0 000 3zM17 19.5a1.5 1.5 0 100-3 1.5 1.5 0 000 3z",
  leaf: "M5 19C5 11 11 5 19 5c0 8-6 14-14 14zM5 19l8-8",
  handshake: "M3 11l4-4 4 2 3-2 7 4M3 11l5 5 2-1 2 2 2-1 2 1 4-5M8 16l3-3M12 17l2-2",
  shieldCheck: "M12 3l7 3v6c0 4.5-3 7.5-7 9-4-1.5-7-4.5-7-9V6zM9 12l2 2 4-4",
  refund: "M4 12a8 8 0 103-6.3M4 4v4h4M12 8v8M14.5 9.5h-3.2a1.6 1.6 0 000 3.2h1.4a1.6 1.6 0 010 3.2H9.5",
  check: "M5 12l4 4 10-10",
  arrowRight: "M5 12h14M13 6l6 6-6 6",
};

export type IconName = keyof typeof iconPaths;

export function Icon({ name, className = "size-6" }: { name: IconName; className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      className={className}
    >
      <path d={iconPaths[name]} />
    </svg>
  );
}
