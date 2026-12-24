const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5083';

function formatErrorMessage(body, status) {
  if (body?.errors && typeof body.errors === 'object') {
    const fieldMessages = Object.entries(body.errors)
      .flatMap(([field, messages]) => {
        const list = Array.isArray(messages) ? messages : [messages];
        return list
          .filter(Boolean)
          .map((msg) => (field && field !== '$' ? `${field}: ${msg}` : String(msg)));
      });

    if (fieldMessages.length > 0) {
      return fieldMessages.join(' ');
    }
  }

  return body?.message || body?.detail || body?.title || `Request failed with status ${status}`;
}

/**
 * Shared fetch wrapper.
 * Uses credentials: 'include' so HttpOnly JWT cookies are sent automatically.
 * Supports both standard JSON and ASP.NET Core RFC 7807 application/problem+json responses.
 */
export async function apiFetch(path, options = {}) {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...options,
    credentials: 'include',
    headers: {
      'Content-Type': 'application/json',
      ...(options.headers || {}),
    },
  });

  const contentType = response.headers.get('content-type') || '';
  const isJson = contentType.includes('application/json') || contentType.includes('+json');
  const body = isJson ? await response.json() : null;

  if (!response.ok) {
    const error = new Error(formatErrorMessage(body, response.status));
    error.status = response.status;
    error.body = body;
    error.fieldErrors = body?.errors || null;
    throw error;
  }

  return body;
}
