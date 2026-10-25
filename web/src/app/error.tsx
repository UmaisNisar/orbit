"use client";

import { EmptyState } from "@/components/ui";

export default function Error({ reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return (
    <div className="page pb-nav pt-16">
      <EmptyState
        title="Something went wrong on this page"
        action={
          <button type="button" onClick={reset} className="press inline-flex h-11 items-center rounded-full bg-accent px-5 font-medium text-accent-ink">
            Try again
          </button>
        }
      >
        <p>{typeof navigator !== "undefined" && !navigator.onLine ? "You appear to be offline." : "It’s been logged. Trying again usually works."}</p>
      </EmptyState>
    </div>
  );
}
