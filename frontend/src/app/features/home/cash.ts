/** Amounts a customer is likely to hand over: the total rounded up to the next notes, smallest first. */
export function cashChoices(total: number) {
  if (total <= 0) return [];
  const notes = [...(total < 10 ? [1] : []), 5, 10, 20, 50, 100, 200, 500];
  const rounded = notes.map((note) => Math.ceil(total / note) * note).filter((amount) => amount > total);
  return [...new Set(rounded)].sort((a, b) => a - b).slice(0, 3);
}
