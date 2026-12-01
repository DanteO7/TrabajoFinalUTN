using backend_proyecto.Config;
using backend_proyecto.Utils;
using Microsoft.EntityFrameworkCore;
using Xunit;
using PaymentEntity = backend_proyecto.Models.Payment;
using StudentEntity = backend_proyecto.Models.Student;
using UserEntity = backend_proyecto.Models.User;

namespace UnitTests.Services.Search
{
    public class PostgresTextSearchShould
    {
        [Theory]
        [InlineData("ana", "Ana", "María")]
        [InlineData("ANA", "Ana", "María")]
        [InlineData("ana mar", "Ana", "María")]
        [InlineData("ANA   MAR", "Ana", "María")]
        [InlineData("ana maria", "Ana", "María")]
        [InlineData("maria", "Ana", "María")]
        [InlineData("martinez", "Martín", "Martínez")]
        [InlineData("martín", "Martin", "López")]
        [InlineData("jose", "José", "García")]
        [InlineData("josé", "Jose", "Pérez")]
        public void SearchStudentsByEveryNameTermIgnoringCaseAndAccents(
            string search,
            string expectedName,
            string expectedSurname)
        {
            var students = StudentExamples();

            var result = students
                .AsQueryable()
                .SearchStudents(search)
                .ToList();

            Assert.Contains(
                result,
                student =>
                    student.Name == expectedName &&
                    student.Surname == expectedSurname
            );
        }

        [Fact]
        public void SearchStudentsKeepsTenantFilterAndSupportsPagingAfterSearch()
        {
            var students = StudentExamples()
                .Concat(
                [
                    NewStudent(20, 2, "Ana", "María"),
                    NewStudent(21, 1, "Ana", "Marín"),
                    NewStudent(22, 1, "Ana", "Martínez")
                ]);

            var query = students
                .AsQueryable()
                .Where(student => student.TenantId == 1)
                .SearchStudents("ana")
                .OrderBy(student => student.Id);

            Assert.Equal(3, query.Count());
            Assert.Equal(
                new[] { 21, 22 },
                query.Skip(1).Take(2).Select(student => student.Id).ToArray()
            );
        }

        [Fact]
        public void SearchPaymentsUsesDisplayedPayerAndSupportsMissingRelations()
        {
            var payments = new[]
            {
                NewPayment(1, NewUser("Ana", "María"), null),
                NewPayment(2, null, NewStudent(2, 1, "José", "Pérez")),
                NewPayment(
                    3,
                    NewUser("Juan", "Pérez"),
                    NewStudent(3, 1, "Ana", "María")
                ),
                new PaymentEntity { Id = 4 }
            };

            Assert.Equal(
                new[] { 1 },
                payments
                    .AsQueryable()
                    .SearchPayers("ana mar")
                    .Select(payment => payment.Id)
                    .ToArray()
            );
            Assert.Equal(
                new[] { 1 },
                payments
                    .AsQueryable()
                    .SearchPayers("maria")
                    .Select(payment => payment.Id)
                    .ToArray()
            );
            Assert.Equal(
                new[] { 1 },
                payments
                    .AsQueryable()
                    .SearchPayers("ANA")
                    .Select(payment => payment.Id)
                    .ToArray()
            );
            Assert.Equal(
                new[] { 2 },
                payments
                    .AsQueryable()
                    .SearchPayers("josé")
                    .Select(payment => payment.Id)
                    .ToArray()
            );
            Assert.Equal(
                new[] { 2 },
                payments
                    .AsQueryable()
                    .SearchPayers("jose")
                    .Select(payment => payment.Id)
                    .ToArray()
            );
            Assert.Equal(
                new[] { 2, 3 },
                payments
                    .AsQueryable()
                    .SearchPayers("perez")
                    .Select(payment => payment.Id)
                    .OrderBy(id => id)
                    .ToArray()
            );
            Assert.Empty(
                payments
                    .AsQueryable()
                    .SearchPayers("ana")
                    .Where(payment => payment.Id == 3)
            );
        }

        [Fact]
        public void SearchPaymentsCombinesWithTenantStatusAndDateFiltersBeforePaging()
        {
            var payments = new[]
            {
                PaymentExample(1, 5, "Paid", new DateTime(2026, 11, 3), "Juan", "Pérez"),
                PaymentExample(2, 5, "Paid", new DateTime(2026, 11, 4), "Juan", "Pérez"),
                PaymentExample(3, 5, "Pending", new DateTime(2026, 11, 5), "Juan", "Pérez"),
                PaymentExample(4, 6, "Paid", new DateTime(2026, 11, 6), "Juan", "Pérez")
            };

            var query = payments
                .AsQueryable()
                .Where(payment =>
                    payment.TenantId == 5 &&
                    payment.Status == "Paid" &&
                    payment.PaymentDate >= new DateTime(2026, 11, 1) &&
                    payment.PaymentDate < new DateTime(2026, 12, 1)
                )
                .SearchPayers("juan perez")
                .OrderBy(payment => payment.Id);

            Assert.Equal(2, query.Count());
            Assert.Equal(
                new[] { 2 },
                query.Skip(1).Take(1).Select(payment => payment.Id).ToArray()
            );
        }

        [Fact]
        public void SearchPredicatesTranslateToPostgresWithUnaccent()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(
                    "Host=localhost;Database=search_tests;Username=test;Password=test"
                )
                .Options;

            using var context = new ApplicationDbContext(options);

            var studentSql = context.Students
                .Where(student => student.TenantId == 1)
                .SearchStudents("ana mar")
                .ToQueryString();
            var paymentSql = context.Payments
                .Where(payment => payment.TenantId == 1)
                .SearchPayers("ana")
                .ToQueryString();

            Assert.True(
                studentSql.Contains("unaccent", StringComparison.OrdinalIgnoreCase)
            );
            Assert.True(
                studentSql.Contains("LIKE", StringComparison.OrdinalIgnoreCase)
            );
            Assert.True(
                paymentSql.Contains("unaccent", StringComparison.OrdinalIgnoreCase)
            );
            Assert.True(
                paymentSql.Contains("LEFT JOIN", StringComparison.OrdinalIgnoreCase)
            );
            Assert.Contains(
                "20261201113000_EnableUnaccentExtension",
                context.Database.GetMigrations()
            );
        }

        private static List<StudentEntity> StudentExamples() =>
        [
            NewStudent(1, 1, "Ana", "María"),
            NewStudent(2, 1, "Martín", "Martínez"),
            NewStudent(3, 1, "Martin", "López"),
            NewStudent(4, 1, "José", "García"),
            NewStudent(5, 1, "Jose", "Pérez")
        ];

        private static StudentEntity NewStudent(
            int id,
            int tenantId,
            string name,
            string surname) =>
            new()
            {
                Id = id,
                TenantId = tenantId,
                Name = name,
                Surname = surname
            };

        private static UserEntity NewUser(string name, string surname) =>
            new()
            {
                Name = name,
                Surname = surname,
                Email = "person@example.com"
            };

        private static PaymentEntity NewPayment(
            int id,
            UserEntity? user,
            StudentEntity? student) =>
            new()
            {
                Id = id,
                User = user,
                Student = student
            };

        private static PaymentEntity PaymentExample(
            int id,
            int tenantId,
            string status,
            DateTime paymentDate,
            string name,
            string surname) =>
            new()
            {
                Id = id,
                TenantId = tenantId,
                Status = status,
                PaymentDate = paymentDate,
                User = NewUser(name, surname)
            };
    }
}
