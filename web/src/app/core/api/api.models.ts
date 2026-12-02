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
  /** Null on a negative case (`expectRefusal`): the system should answer "no relevant information". */
  expectedDocument: string | null;
  expectRefusal: boolean;
  retrievedDocuments: string[];
  /** Positive cases: the expected document was retrieved. */
  hit: boolean;
  /** 1-based position of the expected document among the retrieved ones; null on a miss or a negative case. */
  rank: number | null;
  /** The system answered "no relevant information". */
  refused: boolean;
  cited: boolean;
  answer: string;
}

/** Retrieval metrics cover the positive cases; `refusalRate` covers the negative ones. Rates are 0 on an empty denominator. */
export interface EvaluationReport {
  total: number;
  k: number;
  positiveTotal: number;
  negativeTotal: number;
  /** Count of positive cases whose expected document was retrieved. */
  hitAtK: number;
  hitRate: number;
  hitAt1: number;
  hitRateAt1: number;
  /** Mean reciprocal rank over the positive cases. */
  mrr: number;
  citedRate: number;
  correctRefusals: number;
  refusalRate: number;
  cases: EvaluationCaseResult[];
}
