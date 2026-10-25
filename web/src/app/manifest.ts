import type { MetadataRoute } from "next";

export default function manifest(): MetadataRoute.Manifest {
  return {
    id: "/",
    name: "ORBIT — Your daily brief",
    short_name: "ORBIT",
    description: "Know what's happening. Understand why it matters. Watch only what's worth watching.",
    start_url: "/",
    scope: "/",
    display: "standalone",
    orientation: "portrait",
    background_color: "#f3efe7",
    theme_color: "#f3efe7",
    categories: ["news", "entertainment"],
    icons: [
      { src: "/icons/icon-192.png", sizes: "192x192", type: "image/png", purpose: "any" },
      { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png", purpose: "any" },
      { src: "/icons/maskable-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ],
    shortcuts: [
      { name: "World", url: "/world", icons: [{ src: "/icons/icon-192.png", sizes: "192x192" }] },
      { name: "Tech", url: "/tech", icons: [{ src: "/icons/icon-192.png", sizes: "192x192" }] },
      { name: "Film", url: "/movies", icons: [{ src: "/icons/icon-192.png", sizes: "192x192" }] },
      { name: "Saved", url: "/saved", icons: [{ src: "/icons/icon-192.png", sizes: "192x192" }] },
    ],
  };
}
