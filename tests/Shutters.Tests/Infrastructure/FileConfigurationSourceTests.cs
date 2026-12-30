using System.IO;
using nanoFramework.TestFramework;
using Shutters.Infrastructure;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class FileConfigurationSourceTests
    {
        private const string Path = @"I:\shutters.json";

        [TestMethod]
        public void ReadText_ReturnsNullWithoutAFile_ThenTheTextOfTheFile()
        {
            if (File.Exists(Path))
            {
                Assert.SkipTest("Une configuration existe déjà : ce test l'effacerait.");
            }

            IConfigurationSource source = new FileConfigurationSource();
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
