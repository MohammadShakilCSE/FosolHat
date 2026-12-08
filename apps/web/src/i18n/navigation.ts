import { createNavigation } from "next-intl/navigation";
import { routing } from "./routing";

// Use these instead of next/link and next/navigation: they keep the current language in the URL.
// <Link href="/login"> goes to /login in English and /bn/login in Bangla.
export const { Link, redirect, usePathname, useRouter } = createNavigation(routing);
