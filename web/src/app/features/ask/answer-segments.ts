export type AnswerSegment = { text: string } | { marker: number };

/** Splits an answer into plain text and `[n]` markers; only 1..citationCount count as citations. */
export function splitAnswer(answer: string, citationCount: number): AnswerSegment[] {
  const segments: AnswerSegment[] = [];
  let last = 0;
  for (const match of answer.matchAll(/\[(\d+)\]/g)) {
    const n = Number(match[1]);
    if (n < 1 || n > citationCount) continue;
    if (match.index > last) segments.push({ text: answer.slice(last, match.index) });
    segments.push({ marker: n });
    last = match.index + match[0].length;
  }
  if (last < answer.length) segments.push({ text: answer.slice(last) });
  return segments;
}
