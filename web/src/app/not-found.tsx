import Link from "next/link";
import { EmptyState } from "@/components/ui";

export default function NotFound() {
  return (
    <div className="page pb-nav pt-16">
      <EmptyState
        title="This page isn’t in ORBIT"
        action={<Link href="/" className="press inline-flex h-11 items-center rounded-full bg-accent px-5 font-medium text-accent-ink">Today’s brief</Link>}
      >
        <p>The link may be old, or the story may have left ORBIT’s three-week window.</p>
      </EmptyState>
    </div>
  );
}
