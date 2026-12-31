using System.IO;
using nanoFramework.TestFramework;
using Shutters.Infrastructure;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class FileConfigurationSourceTests
    {
        private const string Path = @"I:\test.json";

        /// <summary>
        /// Without a file, the source answers null instead of failing. With one, it returns the text with its accents
        /// intact. The disk is the one of the virtual device, not of the PC.
        /// </summary>
        [TestMethod]
        public void ReadText_ReturnsNullWithoutAFile_ThenTheTextOfTheFile()
        {
            if (File.Exists(Path))
            {
                Assert.SkipTest("Une configuration existe déjà : ce test l'effacerait.");
            }

            IConfigurationSource source = new FileConfigurationSource(Path);
            Assert.IsNull(source.ReadText());

            File.WriteAllText(Path, "{\"name\":\"Fenêtre\"}");

            try
            {
                Assert.AreEqual("{\"name\":\"Fenêtre\"}", source.ReadText());
            }
            finally
            {
                File.Delete(Path);
            }
        }
    }
}
