using BrickGame.Data;
using NUnit.Framework;

namespace BrickGame.Tests
{
    /// <summary>Перевірка назв файлів, які вводить користувач.</summary>
    public class FileNameTests
    {
        [TestCase("Мій рівень")]
        [TestCase("Level 1")]
        [TestCase("v1.2")]
        [TestCase("CONTROL")]
        public void CorrectName_IsAccepted(string name)
        {
            Assert.IsNull(Storage.NameProblem(name));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void EmptyName_IsRejected(string name)
        {
            StringAssert.Contains("порожньою", Storage.NameProblem(name));
        }

        [TestCase("рівень?")]
        [TestCase("a/b")]
        [TestCase("..\\config")]
        public void ForbiddenCharacters_AreRejected(string name)
        {
            StringAssert.Contains("заборонені символи", Storage.NameProblem(name));
        }

        [TestCase("CON")]
        [TestCase("nul")]
        [TestCase("COM1.txt")]
        public void ReservedName_IsRejected(string name)
        {
            StringAssert.Contains("зарезервована", Storage.NameProblem(name));
        }

        [Test]
        public void NameEndingWithDot_IsRejected()
        {
            StringAssert.Contains("крапкою", Storage.NameProblem("рівень."));
        }

        [Test]
        public void NameOfMaximumLength_IsAccepted()
        {
            Assert.IsNull(Storage.NameProblem(new string('а', Storage.MaxNameLength)));
        }

        [Test]
        public void TooLongName_IsRejected()
        {
            StringAssert.Contains("задовга", Storage.NameProblem(new string('а', Storage.MaxNameLength + 1)));
        }
    }
}
