import type { ReactNode } from "react";
import { Navigate } from "react-router";
import { isFieldUser, useSession } from "./session";

/** Shows the page only to logged-in hub agents and drivers; everyone else goes to the login page. */
export function RequireFieldUser({ children }: { children: ReactNode }) {
  const session = useSession();

  if (!isFieldUser(session)) {
    return <Navigate to="/login" replace />;
  }

  return children;
}
