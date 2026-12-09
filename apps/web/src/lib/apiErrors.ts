/**
 * Turns an API error into a key in messages/*.json "Errors", e.g. "order.cutoff_passed".
 * The API answers errors with ProblemDetails: "title" is a stable code such as "order.cutoff_passed".
 */
export function getErrorCode(status: number, error: { title?: string | null; errors?: unknown } | undefined): string {
  // 401: the login has expired or was revoked.
  if (status === 401) {
    return "session_expired";
  }

  // Validation errors (400) come with a list of fields.
  if (error?.errors) {
    return "invalid_input";
  }

  // Our own codes always contain a dot ("organization.not_owner").
  if (error?.title && error.title.includes(".")) {
    return error.title;
  }

  // 403 without our own code: the role doesn't allow it. Buyer pages: a team account (Ops, Admin).
  if (status === 403) {
    return "not_a_buyer";
  }

  return "unknown";
}
