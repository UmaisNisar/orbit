"use client";

import { useState } from "react";
import { IconCulture, IconFilm, IconTech, IconTv, IconWorld } from "@/components/icons";

type Fallback = "world" | "tech" | "movie" | "tv" | "culture";

const FALLBACK_ICON = { world: IconWorld, tech: IconTech, movie: IconFilm, tv: IconTv, culture: IconCulture };

/**
 * An image in a fixed-ratio frame. The frame reserves its space before the image
 * arrives (no layout shift), fades the image in, and if a publisher's image fails
 * it shows a quiet typographic placeholder instead of a broken icon.
 */
export function Picture({
  src,
  alt,
  ratio,
  className = "",
  fallback = "world",
  priority = false,
  sizes,
  credit,
  imgClassName = "",
}: {
  src: string | null;
  alt: string;
  ratio: string;
  className?: string;
  fallback?: Fallback;
  priority?: boolean;
  sizes?: string;
  credit?: string | null;
  imgClassName?: string;
}) {
  const [state, setState] = useState<"loading" | "ready" | "error">(src ? "loading" : "error");
  const Icon = FALLBACK_ICON[fallback];

  return (
    <div className={`img-frame hover-img ${className}`} style={{ aspectRatio: ratio }} data-state={state}>
      {state !== "error" && src ? (
        // eslint-disable-next-line @next/next/no-img-element -- third-party images at publisher-chosen sizes; Next's optimiser would add a hop and a quota
        <img
          src={src}
          alt={alt}
          sizes={sizes}
          loading={priority ? "eager" : "lazy"}
          decoding="async"
          fetchPriority={priority ? "high" : "auto"}
          referrerPolicy="no-referrer"
          className={imgClassName}
          ref={(el) => {
            if (el?.complete && el.naturalWidth > 0 && state === "loading") setState("ready");
          }}
          onLoad={() => setState("ready")}
          onError={() => setState("error")}
        />
      ) : (
        <div aria-hidden className="absolute inset-0 grid place-items-center bg-[radial-gradient(120%_90%_at_30%_20%,var(--surface-2),var(--surface))] text-ink-3/60">
          <Icon size={36} strokeWidth={1.1} />
        </div>
      )}
      {credit && state === "ready" && (
        <span className="absolute right-2 bottom-1.5 z-10 rounded bg-black/35 px-1.5 py-0.5 text-[0.62rem] font-medium tracking-wide text-white/85 backdrop-blur-sm">
          {credit}
        </span>
      )}
    </div>
  );
}
