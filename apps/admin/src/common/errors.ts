// Turns an API error into a sentence for a message box.
// The API answers errors with ProblemDetails: "title" is a stable code ("category.name_taken"),
// "detail" is an English explanation, and validation errors list the fields in "errors".

interface ApiProblem {
  title?: string | null;
  detail?: string | null;
  status?: number | null;
  errors?: Record<string, string[]>;
}

export function getErrorMessage(error: unknown): string {
  if (error === null || error === undefined) {
    return "Something went wrong.";
  }

  // A network failure (API not running, no internet) is a thrown Error, not a ProblemDetails.
  if (error instanceof Error) {
    return "Could not reach the server. Check your connection and try again.";
  }

  const problem = error as ApiProblem;

  if (problem.errors) {
    const messages = Object.values(problem.errors).flat();
    if (messages.length > 0) {
      return messages.join(" ");
    }
  }

  if (problem.status === 403) {
    return "You don't have permission to do this.";
  }

  if (problem.detail) {
    return problem.detail;
  }

  return problem.title ?? "Something went wrong.";
}