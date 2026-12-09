import type { ReactNode } from "react";
import { Navigate } from "react-router";
import { isHubAgent, useSession } from "./session";

/** Shows the page only to logged-in hub agents; everyone else goes to the login page. */
export function RequireHubAgent({ children }: { children: ReactNode }) {
  const session = useSession();

  if (!isHubAgent(session)) {
    return <Navigate to="/login" replace />;
  }

  return children;
}
