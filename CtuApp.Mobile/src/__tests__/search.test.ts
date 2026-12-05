import { coverlessLast, validateQuery } from '@/features/books/search';

describe('coverlessLast', () => {
  it('knihy bez EAN (bez obálky) dá na konec a zachová pořadí ostatních', () => {
    const books = [
      { id: 1, ean: null },
      { id: 2, ean: '9788000000001' },
      { id: 3, ean: '' },
      { id: 4, ean: '9788000000002' },
    ];
    expect(coverlessLast(books).map((b) => b.id)).toEqual([2, 4, 1, 3]);
  });

  it('když mají všechny obálku, vrátí stejné pole', () => {
    const books = [{ id: 1, ean: '978' }];
    expect(coverlessLast(books)).toBe(books);
  });
});

describe('validateQuery', () => {
  it('odmítne dotaz jen ze zástupných znaků', () => {
    expect(validateQuery('%%')).toBe('invalid');
    expect(validateQuery('Babička')).toBe('ok');
  });
});
