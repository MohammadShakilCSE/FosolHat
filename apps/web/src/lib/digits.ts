/** People with a Bangla keyboard type ০১৭১২৩৪৫৬৭৮. The API expects 01712345678. */
export function toEnglishDigits(text: string): string {
  const banglaDigits = "০১২৩৪৫৬৭৮৯";
  let result = "";

  for (const character of text.trim()) {
    const index = banglaDigits.indexOf(character);
    result += index === -1 ? character : String(index);
  }

  return result;
}
