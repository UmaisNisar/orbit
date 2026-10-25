// Loading states drawn in the shape of the real layouts, so content lands where the
// placeholder was and nothing shifts.

function Bar({ w, h = "1rem", className = "" }: { w: string; h?: string; className?: string }) {
  return <div className={`skeleton ${className}`} style={{ width: w, height: h }} />;
}

export function BriefSkeleton() {
  return (
    <div className="page pb-nav" aria-busy="true" aria-label="Loading your brief">
      <div className="h-[calc(var(--topbar-h)+env(safe-area-inset-top))] lg:hidden" />
      <div className="pt-2 pb-7 lg:pt-12 lg:pb-10">
        <Bar w="14rem" h="0.75rem" />
        <Bar w="min(26rem,80%)" h="3rem" className="mt-3" />
        <Bar w="min(32rem,90%)" h="1.2rem" className="mt-4" />
        <Bar w="11rem" h="2.2rem" className="mt-7 rounded-full" />
      </div>
      <div className="grid gap-6 lg:grid-cols-12 lg:gap-10 lg:border-t lg:border-rule lg:pt-10">
        <div className="skeleton -mx-[var(--gutter)] aspect-[3/2] rounded-none md:mx-0 lg:col-span-7" />
        <div className="lg:col-span-5">
          <Bar w="10rem" h="0.75rem" />
          <Bar w="95%" h="2.2rem" className="mt-4" />
          <Bar w="70%" h="2.2rem" className="mt-2" />
          <Bar w="100%" className="mt-6" />
          <Bar w="92%" className="mt-2" />
          <Bar w="80%" className="mt-2" />
        </div>
      </div>
      <ListSkeleton rows={4} className="mt-14" />
    </div>
  );
}

export function ListSkeleton({ rows = 5, className = "" }: { rows?: number; className?: string }) {
  return (
    <div className={className}>
      <div className="border-t-2 border-rule-strong pt-3"><Bar w="9rem" h="1.4rem" /></div>
      <div className="divide-y divide-rule">
        {Array.from({ length: rows }, (_, i) => (
          <div key={i} className="py-6">
            <Bar w="8rem" h="0.7rem" />
            <Bar w="85%" h="1.35rem" className="mt-3" />
            <Bar w="100%" className="mt-3" />
            <Bar w="75%" className="mt-2" />
          </div>
        ))}
      </div>
    </div>
  );
}

export function SectionSkeleton() {
  return (
    <div className="page pb-nav" aria-busy="true" aria-label="Loading stories">
      <div className="h-[calc(var(--topbar-h)+env(safe-area-inset-top))] lg:hidden" />
      <div className="pt-2 pb-6 lg:pt-12 lg:pb-8">
        <Bar w="5rem" h="0.75rem" />
        <Bar w="12rem" h="3rem" className="mt-3" />
        <Bar w="min(34rem,90%)" h="1.2rem" className="mt-4" />
      </div>
      <div className="flex gap-2 border-b border-rule py-3">
        {[3.5, 6, 7, 5, 6].map((w, i) => <Bar key={i} w={`${w}rem`} h="2.25rem" className="rounded-full" />)}
      </div>
      <div className="grid gap-6 pt-4 lg:grid-cols-12 lg:gap-10">
        <div className="skeleton -mx-[var(--gutter)] aspect-[3/2] rounded-none md:mx-0 lg:col-span-7" />
        <div className="lg:col-span-5">
          <Bar w="95%" h="2.2rem" />
          <Bar w="70%" h="2.2rem" className="mt-2" />
          <Bar w="100%" className="mt-6" />
          <Bar w="88%" className="mt-2" />
        </div>
      </div>
    </div>
  );
}

export function ScreenSkeleton() {
  return (
    <div className="screen-room min-h-dvh" aria-busy="true" aria-label="Loading titles">
      <div className="page pb-nav">
        <div className="h-[calc(var(--topbar-h)+env(safe-area-inset-top))] lg:hidden" />
        <div className="pt-2 pb-7 lg:pt-12 lg:pb-9">
          <Bar w="6rem" h="0.75rem" />
          <Bar w="9rem" h="3rem" className="mt-3" />
          <Bar w="min(34rem,90%)" h="1.2rem" className="mt-4" />
        </div>
        <div className="skeleton -mx-[var(--gutter)] h-[22rem] rounded-none md:mx-0 md:rounded-[10px]" />
        <div className="mt-10 grid grid-cols-2 gap-x-4 gap-y-10 sm:grid-cols-3 md:gap-x-6 lg:grid-cols-5">
          {Array.from({ length: 5 }, (_, i) => (
            <div key={i}>
              <div className="skeleton aspect-[2/3] rounded-[6px]" />
              <Bar w="80%" h="1.1rem" className="mt-3" />
              <Bar w="60%" h="0.8rem" className="mt-2" />
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}

export function ArticleSkeleton() {
  return (
    <div className="page pb-nav" aria-busy="true" aria-label="Loading story">
      <div className="h-[calc(var(--topbar-h)+env(safe-area-inset-top))] lg:hidden" />
      <div className="lg:grid lg:grid-cols-12 lg:gap-12 lg:pt-10">
        <div className="lg:col-span-8">
          <div className="max-w-[44rem] pt-2">
            <Bar w="10rem" h="0.75rem" />
            <Bar w="100%" h="2.4rem" className="mt-4" />
            <Bar w="75%" h="2.4rem" className="mt-2" />
            <Bar w="16rem" h="0.8rem" className="mt-5" />
          </div>
          <div className="skeleton -mx-[var(--gutter)] mt-6 aspect-video rounded-none md:mx-0 md:rounded-[4px]" />
          <div className="mt-7 max-w-[44rem] space-y-2.5">
            <Bar w="100%" h="1.2rem" />
            <Bar w="96%" h="1.2rem" />
            <Bar w="60%" h="1.2rem" />
          </div>
        </div>
        <div className="hidden lg:col-span-4 lg:block">
          <div className="skeleton h-72 rounded-[10px]" />
        </div>
      </div>
    </div>
  );
}
