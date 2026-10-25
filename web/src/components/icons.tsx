import type { SVGProps } from "react";

// ORBIT's icon set: 24px grid, 1.5 stroke, round joins. Drawn to share one geometry
// (circles and soft arcs) with the wordmark rather than borrowed from a generic set.

type P = SVGProps<SVGSVGElement> & { size?: number };

function Svg({ size = 22, children, ...rest }: P) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.5}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
      {...rest}
    >
      {children}
    </svg>
  );
}

/** The ORBIT mark: a ringed planet. The ring passes behind the body, then in front of it. */
export const OrbitMark = ({ gap = "var(--bg)", ...p }: P & { gap?: string }) => (
  <Svg {...p}>
    <g transform="translate(12 12) rotate(-22)">
      <ellipse cx="0" cy="0" rx="10.4" ry="3.7" />
      <circle cx="0" cy="0" r="5" fill="currentColor" stroke={gap} strokeWidth="1.3" />
      <path d="M -10.4 0 A 10.4 3.7 0 0 0 10.4 0" stroke={gap} strokeWidth="3.4" />
      <path d="M -10.4 0 A 10.4 3.7 0 0 0 10.4 0" />
    </g>
  </Svg>
);

export const IconToday = (p: P) => (
  <Svg {...p}>
    <g transform="translate(12 12) rotate(-28)">
      <path d="M -4.6 -1.6 A 9.8 2.9 0 0 1 4.6 -1.6" />
      <circle cx="0" cy="0" r="5.2" fill="currentColor" stroke="none" />
      <path d="M -9.8 0 A 9.8 2.9 0 0 0 9.8 0 M -9.8 0 A 9.8 2.9 0 0 1 -4.9 -2.5 M 9.8 0 A 9.8 2.9 0 0 0 4.9 -2.5" />
    </g>
  </Svg>
);

export const IconWorld = (p: P) => (
  <Svg {...p}>
    <circle cx="12" cy="12" r="8.75" />
    <path d="M3.5 9.5h17M3.5 14.5h17" />
    <path d="M12 3.25c2.4 2.3 3.6 5.2 3.6 8.75s-1.2 6.45-3.6 8.75c-2.4-2.3-3.6-5.2-3.6-8.75S9.6 5.55 12 3.25Z" />
  </Svg>
);

export const IconTech = (p: P) => (
  <Svg {...p}>
    <rect x="6.25" y="6.25" width="11.5" height="11.5" rx="2.5" />
    <rect x="9.5" y="9.5" width="5" height="5" rx="1" />
    <path d="M9.5 3.5v2.75M14.5 3.5v2.75M9.5 17.75v2.75M14.5 17.75v2.75M3.5 9.5h2.75M3.5 14.5h2.75M17.75 9.5h2.75M17.75 14.5h2.75" />
  </Svg>
);

export const IconFilm = (p: P) => (
  <Svg {...p}>
    <rect x="3.75" y="4.75" width="16.5" height="14.5" rx="2.5" />
    <path d="M7.75 4.75v14.5M16.25 4.75v14.5M3.75 9.5h4M3.75 14.5h4M16.25 9.5h4M16.25 14.5h4" />
  </Svg>
);

export const IconTv = (p: P) => (
  <Svg {...p}>
    <rect x="3.25" y="5.75" width="17.5" height="11.5" rx="2.5" />
    <path d="M9 20.25h6M12 17.25v3" />
  </Svg>
);

/** Internet culture: a speech bubble with a spark — the conversation everyone's having. */
export const IconCulture = (p: P) => (
  <Svg {...p}>
    <path d="M5.25 4.75h13.5a2.25 2.25 0 0 1 2.25 2.25v7.25a2.25 2.25 0 0 1-2.25 2.25H12.5l-4.25 3.5v-3.5h-3A2.25 2.25 0 0 1 3 14.25V7a2.25 2.25 0 0 1 2.25-2.25Z" />
    <path d="M12 7.6l.95 2.15 2.15.95-2.15.95L12 13.8l-.95-2.15-2.15-.95 2.15-.95Z" fill="currentColor" strokeWidth="1" />
  </Svg>
);

export const IconSearch = (p: P) => (
  <Svg {...p}>
    <circle cx="10.75" cy="10.75" r="6.5" />
    <path d="m15.5 15.5 4.75 4.75" />
  </Svg>
);

export const IconBookmark = ({ filled, ...p }: P & { filled?: boolean }) => (
  <Svg {...p}>
    <path d="M6.75 4.75A1.75 1.75 0 0 1 8.5 3h7a1.75 1.75 0 0 1 1.75 1.75v15.5L12 16.5l-5.25 3.75V4.75Z" fill={filled ? "currentColor" : "none"} />
  </Svg>
);

export const IconSettings = (p: P) => (
  <Svg {...p}>
    <path d="M4 7h9M17 7h3M4 17h3M11 17h9" />
    <circle cx="15" cy="7" r="2" />
    <circle cx="9" cy="17" r="2" />
  </Svg>
);

export const IconUser = (p: P) => (
  <Svg {...p}>
    <circle cx="12" cy="12" r="8.75" />
    <circle cx="12" cy="10" r="2.9" />
    <path d="M6.6 18.4c1.2-2 3.1-3 5.4-3s4.2 1 5.4 3" />
  </Svg>
);

export const IconShare = (p: P) => (
  <Svg {...p}>
    <path d="M12 3.5v11M8 7.25l4-3.75 4 3.75" />
    <path d="M7.5 10.5H6.25A1.75 1.75 0 0 0 4.5 12.25v6.5c0 .97.78 1.75 1.75 1.75h11.5c.97 0 1.75-.78 1.75-1.75v-6.5c0-.97-.78-1.75-1.75-1.75H16.5" />
  </Svg>
);

export const IconBack = (p: P) => (
  <Svg {...p}>
    <path d="M14.5 5.5 8 12l6.5 6.5" />
  </Svg>
);

export const IconChevron = (p: P) => (
  <Svg {...p}>
    <path d="m9.5 5.5 6.5 6.5-6.5 6.5" />
  </Svg>
);

export const IconExternal = (p: P) => (
  <Svg {...p}>
    <path d="M13.5 4.5h6v6M19.5 4.5l-8.25 8.25" />
    <path d="M17.5 13.75v4c0 .97-.78 1.75-1.75 1.75H6.25c-.97 0-1.75-.78-1.75-1.75v-9.5c0-.97.78-1.75 1.75-1.75h4" />
  </Svg>
);

export const IconRefresh = (p: P) => (
  <Svg {...p}>
    <path d="M19.25 12a7.25 7.25 0 1 1-2.1-5.1" />
    <path d="M19.5 4.5v3.75h-3.75" />
  </Svg>
);

export const IconClose = (p: P) => (
  <Svg {...p}>
    <path d="m6.5 6.5 11 11M17.5 6.5l-11 11" />
  </Svg>
);

export const IconSun = (p: P) => (
  <Svg {...p}>
    <circle cx="12" cy="12" r="3.75" />
    <path d="M12 3v1.75M12 19.25V21M3 12h1.75M19.25 12H21M5.6 5.6l1.25 1.25M17.15 17.15l1.25 1.25M5.6 18.4l1.25-1.25M17.15 6.85l1.25-1.25" />
  </Svg>
);

export const IconMoon = (p: P) => (
  <Svg {...p}>
    <path d="M19.5 14.6A7.75 7.75 0 0 1 9.4 4.5a7.75 7.75 0 1 0 10.1 10.1Z" />
  </Svg>
);

export const IconCheck = (p: P) => (
  <Svg {...p}>
    <path d="m5.5 12.5 4.25 4.25L18.5 8" />
  </Svg>
);

export const IconPlus = (p: P) => (
  <Svg {...p}>
    <path d="M12 5.5v13M5.5 12h13" />
  </Svg>
);

export const IconMinus = (p: P) => (
  <Svg {...p}>
    <path d="M5.5 12h13" />
  </Svg>
);

export const IconEye = (p: P) => (
  <Svg {...p}>
    <path d="M2.75 12S6 5.75 12 5.75 21.25 12 21.25 12 18 18.25 12 18.25 2.75 12 2.75 12Z" />
    <circle cx="12" cy="12" r="2.75" />
  </Svg>
);

export const IconPlay = (p: P) => (
  <Svg {...p}>
    <circle cx="12" cy="12" r="8.75" />
    <path d="M10.25 9v6l5-3-5-3Z" />
  </Svg>
);

export const IconInfo = (p: P) => (
  <Svg {...p}>
    <circle cx="12" cy="12" r="8.75" />
    <path d="M12 11v5M12 8h.01" />
  </Svg>
);

export const IconOffline = (p: P) => (
  <Svg {...p}>
    <path d="M3 3l18 18" />
    <path d="M8.5 16.2a5 5 0 0 1 7-.1M5.2 12.9a9.5 9.5 0 0 1 4-2.4M2.5 9.6A13.5 13.5 0 0 1 6.4 7M14.2 10.4a9.5 9.5 0 0 1 4.6 2.5M11 6.1a13.5 13.5 0 0 1 10.5 3.5" />
    <circle cx="12" cy="19.25" r="0.6" fill="currentColor" />
  </Svg>
);

export const IconArrowRight = (p: P) => (
  <Svg {...p}>
    <path d="M4.5 12h15M13.5 6l6 6-6 6" />
  </Svg>
);
