import { formatTransferInput, normalizeTransferCode } from '@/features/transfer/code';

describe('kód pro přenos', () => {
  it('normalizuje psaní s mezerami, pomlčkou a malými písmeny', () => {
    expect(normalizeTransferCode('abcde-fghjk')).toBe('ABCDEFGHJK');
    expect(normalizeTransferCode(' ABCDE FGHJK ')).toBe('ABCDEFGHJK');
  });
  it('odmítne špatnou délku a zaměnitelné znaky', () => {
    expect(normalizeTransferCode('ABCDE')).toBeNull();
    expect(normalizeTransferCode('ABCDE-FGHJ0')).toBeNull();
    expect(normalizeTransferCode('ABCDE-FGHJL')).toBeNull();
  });
  it('při psaní doplní pomlčku', () => {
    expect(formatTransferInput('abcdefg')).toBe('ABCDE-FG');
    expect(formatTransferInput('abc')).toBe('ABC');
    expect(formatTransferInput('ABCDEFGHJKMN')).toBe('ABCDE-FGHJK');
  });
});
