using backend_proyecto.Models;
using System.Globalization;
using System.Text;

namespace backend_proyecto.Utils
{
    public static class PostgresTextSearch
    {
        public static string Unaccent(string value)
        {
            var decomposed = value.Normalize(NormalizationForm.FormD);
            var result = new StringBuilder(decomposed.Length);

            foreach (var character in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) !=
                    UnicodeCategory.NonSpacingMark)
                {
                    result.Append(character);
                }
            }

            return result.ToString().Normalize(NormalizationForm.FormC);
        }

        public static IQueryable<Student> SearchStudents(
            this IQueryable<Student> query,
            string? search)
        {
            foreach (var term in GetTerms(search))
            {
                query = query.Where(student =>
                    Unaccent(student.Name).ToLower().Contains(term) ||
                    Unaccent(student.Surname).ToLower().Contains(term) ||
                    (
                        student.User != null &&
                        Unaccent(student.User.Email).ToLower().Contains(term)
                    )
                );
            }

            return query;
        }

        public static IQueryable<Payment> SearchPayers(
            this IQueryable<Payment> query,
            string? search)
        {
            foreach (var term in GetTerms(search))
            {
                query = query.Where(payment =>
                    (
                        payment.User != null &&
                        (
                            Unaccent(payment.User.Name).ToLower().Contains(term) ||
                            Unaccent(payment.User.Surname).ToLower().Contains(term)
                        )
                    ) ||
                    (
                        payment.User == null &&
                        payment.Student != null &&
                        (
                            Unaccent(payment.Student.Name).ToLower().Contains(term) ||
                            Unaccent(payment.Student.Surname).ToLower().Contains(term)
                        )
                    )
                );
            }

            return query;
        }

        private static IEnumerable<string> GetTerms(string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return [];
            }

            return search
                .Split(
                    (char[]?)null,
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries
                )
                .Select(Unaccent)
                .Select(term => term.ToLowerInvariant())
                .Where(term => term.Length > 0);
        }
    }
}
