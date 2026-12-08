import { notFound } from "next/navigation";

// Any address that matches no page (/abc, /bn/abc) shows not-found.tsx inside the normal header and footer.
export default function UnknownPage() {
  notFound();
}
