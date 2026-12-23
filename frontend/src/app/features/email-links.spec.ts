import { parseLink } from './email-links';

describe('parseLink', () => {
  it('keeps plus signs in the token and an ampersand in the address', () =>
    expect(parseLink('user=7&email=tom&sue+till@example.com&token=Cf+/8=')).toEqual({ userId: 7, email: 'tom&sue+till@example.com', token: 'Cf+/8=' }));
  it('reads a reset link, which names no address', () => expect(parseLink('user=7&token=abc')).toEqual({ userId: 7, email: '', token: 'abc' }));
  it('refuses anything else', () => expect([null, '', 'user=x&token=a', 'user=7'].map(parseLink)).toEqual([null, null, null, null]));
});
