import type { ReactNode } from "react";
import { Navigate } from "react-router";
import { isTeamMember, useSession } from "./session";

/** Shows the page only to logged-in Ops and Admin users; everyone else goes to the login page. */
export function RequireTeamMember({ children }: { children: ReactNode }) {
  const session = useSession();

  if (!isTeamMember(session)) {
    return <Navigate to="/login" replace />;
  }

  return children;
}