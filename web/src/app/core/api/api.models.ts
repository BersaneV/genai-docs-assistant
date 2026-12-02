// Types mirror docs/API.md exactly (JSON is camelCase).

/** Limits enforced by the backend; the forms apply the same ones. */
export const LIMITS = {
  titleMax: 200,
  contentMax: 100_000,
  questionMax: 1_000,
  topKMin: 1,
  topKMax: 10,
  topKDefault: 4,
} as const;

export interface Health {
  status: string;
  provider: 'local' | 'bedrock';
}

export interface CreateDocumentRequest {
  title: string;
  content: string;
}

export interface CreatedDocument {
  id: string;
  title: string;
  chunkCount: number;
}

export interface DocumentSummary extends CreatedDocument {
  /** ISO 8601, UTC. */
  createdAt: string;
}

export interface AskRequest {
  question: string;
  topK?: number;
}

export interface Citation {
  documentId: string;
  title: string;
  chunkIndex: number;
  snippet: string;
  /** Cosine similarity of the chunk with the question. */
  score: number;
}

export interface AskResponse {
  /** `[n]` markers refer to `citations[n - 1]`. */
  answer: string;
  provider: string;
  citations: Citation[];
}

export interface EvaluationCaseResult {
  question: string;
  expectedDocument: string;
  retrievedDocuments: string[];
  hit: boolean;
  cited: boolean;
  answer: string;
}

export interface EvaluationReport {
  total: number;
  k: number;
  /** Count of cases whose expected document was retrieved. */
  hitAtK: number;
  hitRate: number;
  citedRate: number;
  cases: EvaluationCaseResult[];
}
