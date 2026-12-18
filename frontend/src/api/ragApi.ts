export interface RagCitedSource {
  number: number;
  chunkId: string;
  document: string;
  title: string;
  score: number;
  text: string;
  cited: boolean;
}

export interface RagAnswerResponse {
  question: string;
  answer: string;
  grounded: boolean;
  mode: string;
  model: string;
  sources: RagCitedSource[];
  invalidCitations: number[];
}

export async function askKitchenGuide(question: string): Promise<RagAnswerResponse> {
  const response = await fetch('/api/rag/ask', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ question }),
  });

  if (!response.ok) {
    let message = `Kysely kotikokkioppaista epäonnistui (tilakoodi ${response.status}).`;
    try {
      const payload = (await response.json()) as { error?: string };
      if (payload.error) {
        message = payload.error;
      }
    } catch {
      // Käytetään oletusvirheviestiä, jos runko ei ole JSONia
    }
    throw new Error(message);
  }

  return (await response.json()) as RagAnswerResponse;
}
