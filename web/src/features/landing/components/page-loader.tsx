"use client";

import { useEffect, useState } from "react";
import Image from "next/image";

export function PageLoader() {
  const [show, setShow] = useState(true);
  useEffect(() => {
    const alreadyLoaded = sessionStorage.getItem("gelyx-loaded");
    const t = setTimeout(() => {
      setShow(false);
      if (!alreadyLoaded) sessionStorage.setItem("gelyx-loaded", "1");
    }, alreadyLoaded ? 0 : 1100);
    return () => clearTimeout(t);
  }, []);
  if (!show) return null;
  return (
    <div className="fixed inset-0 z-[var(--z-loader)] flex items-center justify-center bg-background transition-opacity duration-500">
      <Image src="/brand/isotipo-transparente.png" alt="GELYX Labs" width={64} height={60} className="h-16 w-auto animate-pulse" priority />
    </div>
  );
}
