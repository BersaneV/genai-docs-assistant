import { splitAnswer } from './answer-segments';

describe('splitAnswer', () => {
  it('turns valid markers into marker segments and keeps the surrounding text', () => {
    expect(splitAnswer('Budget. [1] More. [2]', 2)).toEqual([
      { text: 'Budget. ' },
      { marker: 1 },
      { text: ' More. ' },
      { marker: 2 },
    ]);
  });

  it('keeps markers outside 1..count as plain text', () => {
    expect(splitAnswer('A [0] B [3]', 2)).toEqual([{ text: 'A [0] B [3]' }]);
  });

  it('returns no segments for an empty answer', () => {
    expect(splitAnswer('', 1)).toEqual([]);
  });
});
