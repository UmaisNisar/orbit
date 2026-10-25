import type { Metadata } from "next";
import { MobileTopBar } from "@/components/shell/MobileTopBar";
import { SavedList } from "./SavedList";

export const metadata: Metadata = { title: "Saved" };

export default function SavedPage() {
  return (
    <>
      <MobileTopBar title="Saved" back="/" alwaysTitle />
      <div className="page pb-nav">
        <div className="mx-auto max-w-3xl pt-2 lg:pt-12">
          <h1 className="t-display-l">Saved</h1>
          <p className="t-small mt-2 mb-6 text-ink-2">Kept on this device. No account, nothing synced.</p>
          <SavedList />
        </div>
      </div>
    </>
  );
}
