import type { Metadata, Viewport } from "next";
import { Hanken_Grotesk, IBM_Plex_Mono, Newsreader } from "next/font/google";
import { cookies } from "next/headers";
import { DesktopNav } from "@/components/shell/DesktopNav";
import { MobileTabBar } from "@/components/shell/MobileTabBar";
import { ClientRuntime } from "@/components/shell/ClientRuntime";
import { SwipeTabs } from "@/components/shell/SwipeTabs";
import { parseTheme, THEME_COOKIE } from "@/lib/prefs";
import "./globals.css";

const newsreader = Newsreader({
  subsets: ["latin"],
  variable: "--font-newsreader",
  axes: ["opsz"],
  style: ["normal", "italic"],
  display: "swap",
});
const hanken = Hanken_Grotesk({ subsets: ["latin"], variable: "--font-hanken", display: "swap" });
const plexMono = IBM_Plex_Mono({ subsets: ["latin"], weight: ["400", "500"], variable: "--font-plex-mono", display: "swap" });

export const metadata: Metadata = {
  title: { default: "ORBIT — Your daily brief", template: "%s · ORBIT" },
  description: "Know what's happening. Understand why it matters. Watch only what's worth watching.",
  applicationName: "ORBIT",
  appleWebApp: { capable: true, title: "ORBIT", statusBarStyle: "default" },
  formatDetection: { telephone: false },
  icons: {
    icon: [{ url: "/icons/icon-192.png", sizes: "192x192", type: "image/png" }, { url: "/icons/icon.svg", type: "image/svg+xml" }],
    apple: "/icons/apple-touch-icon.png",
  },
};

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  viewportFit: "cover",
  themeColor: [
    { media: "(prefers-color-scheme: light)", color: "#f3efe7" },
    { media: "(prefers-color-scheme: dark)", color: "#121315" },
  ],
};

// Runs before first paint: resolves "system" theme and records the reader's time zone
// so server-rendered times are local from the next request on.
const bootScript = `(()=>{try{var d=document.documentElement;var t=d.getAttribute('data-theme-pref');if(t!=='light'&&t!=='dark'){var m=matchMedia('(prefers-color-scheme: dark)');d.setAttribute('data-theme',m.matches?'dark':'light');m.addEventListener('change',function(e){if(d.getAttribute('data-theme-pref')==='system')d.setAttribute('data-theme',e.matches?'dark':'light')})}var z=Intl.DateTimeFormat().resolvedOptions().timeZone;if(z&&document.cookie.indexOf('orbit-tz='+encodeURIComponent(z))<0)document.cookie='orbit-tz='+encodeURIComponent(z)+';path=/;max-age=31536000;samesite=lax'}catch(e){}})()`;

export default async function RootLayout({ children }: LayoutProps<"/">) {
  const theme = parseTheme((await cookies()).get(THEME_COOKIE)?.value);
  return (
    <html
      lang="en"
      data-theme={theme === "system" ? undefined : theme}
      data-theme-pref={theme}
      className={`${newsreader.variable} ${hanken.variable} ${plexMono.variable}`}
      suppressHydrationWarning
    >
      <head>
        <script dangerouslySetInnerHTML={{ __html: bootScript }} />
      </head>
      <body>
        <a href="#main" className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-[100] focus:rounded-full focus:bg-bg-elev focus:px-4 focus:py-2">
          Skip to content
        </a>
        <DesktopNav />
        <main id="main" className="min-h-dvh">
          {children}
        </main>
        <MobileTabBar />
        <ClientRuntime />
        <SwipeTabs />
      </body>
    </html>
  );
}
