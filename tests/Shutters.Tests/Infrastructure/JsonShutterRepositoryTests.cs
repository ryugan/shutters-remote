using nanoFramework.TestFramework;
using Shutters.Domain.Model;
using Shutters.Infrastructure;
using Shutters.Tests.TestDoubles;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class JsonShutterRepositoryTests
    {
        private const string Address1 = "0x00124B0000000001";
        private const string Address2 = "0x00124B0000000002";

        /// <summary>
        /// A correct file gives every shutter with its fields, accents included, and shows no message.
        /// </summary>
        [TestMethod]
        public void ValidFile_LoadsEveryShutter()
        {
            RecordingStatusDisplay display = new();
            JsonShutterRepository repository = Load(
                Entry(Address1, "Volet chambre 1", ",\"description\":\"Fenêtre côté jardin\"") + "," + Entry(Address2, "Volet salon"),
                display);

            Shutter[] shutters = repository.GetAll();
            Assert.AreEqual(2, shutters.Length);
            Assert.AreEqual(Address1, shutters[0].Id.ToString());
            Assert.AreEqual("Volet chambre 1", shutters[0].Name);
            Assert.AreEqual("Fenêtre côté jardin", shutters[0].Description);
            Assert.AreEqual("", shutters[1].Description);
            Assert.AreEqual("Volet salon", repository.FindById(shutters[1].Id)!.Name);
            Assert.AreEqual(Address2, repository.FindByName("Volet salon")!.Id.ToString());
            Assert.AreEqual("", display.AllMessages);
        }

        /// <summary>No favorite position and a favorite position of 0 (closed) are two different things.</summary>
        [TestMethod]
        public void FavoritePosition_AbsentIsNotZero()
        {
            JsonShutterRepository repository = Load(
                Entry(Address1, "Sans") + "," + Entry(Address2, "Fermé", ",\"favoritePosition\":0"),
                new RecordingStatusDisplay());

            Assert.IsNull(repository.FindByName("Sans")!.FavoritePosition);
            Assert.AreEqual(0, repository.FindByName("Fermé")!.FavoritePosition!.Percent);
        }

        /// <summary>
        /// A favorite below 0 means closed, and above 100 means open, even when it does not fit in 32 bits.
        /// </summary>
        [TestMethod]
        public void FavoritePosition_BeyondTheLimits_StopsAtTheLimit()
        {
            RecordingStatusDisplay display = new();

            Shutter[] shutters = Load(
                Entry(Address1, "Bas", ",\"favoritePosition\":-10") + ","
                + Entry(Address2, "Haut", ",\"favoritePosition\":2147483648"),
                display).GetAll();

            Assert.AreEqual("", display.AllMessages);
            Assert.AreEqual(0, shutters[0].FavoritePosition!.Percent);
            Assert.AreEqual(100, shutters[1].FavoritePosition!.Percent);
        }

        /// <summary>
        /// Puts each possible mistake between two valid shutters. Only the wrong one is refused, and the message gives
        /// its place in the list and the reason.
        /// </summary>
        [TestMethod]
        public void InvalidEntry_IsRefusedWithItsPositionAndReason_AndTheOthersAreLoaded()
        {
            AssertSecondEntryIsRefused(Entry("0x1234", "Volet"), "adresse invalide");
            AssertSecondEntryIsRefused(Entry("0x0000000000000000", "Volet"), "adresse invalide");
            AssertSecondEntryIsRefused("{\"address\":12,\"name\":\"Volet\"}", "adresse invalide");
            AssertSecondEntryIsRefused("{\"name\":\"Volet\"}", "adresse invalide");
            AssertSecondEntryIsRefused(Entry(Address2, ""), "nom absent ou vide");
            AssertSecondEntryIsRefused(Entry(Address2, "  "), "nom absent ou vide");
            AssertSecondEntryIsRefused("{\"address\":\"" + Address2 + "\"}", "nom absent ou vide");
            AssertSecondEntryIsRefused(Entry(Address2, "Volet", ",\"description\":5"), "description invalide");
            AssertSecondEntryIsRefused(Entry(Address2, "Volet", ",\"favoritePosition\":30.5"), "favoritePosition invalide");
            AssertSecondEntryIsRefused(Entry(Address2, "Volet", ",\"favoritePosition\":\"30\""), "favoritePosition invalide");
            AssertSecondEntryIsRefused(Entry(Address2, "Volet", ",\"favoritePosition\":null"), "favoritePosition invalide");
            AssertSecondEntryIsRefused(Entry(Address2, "Volet", ",\"favoritePosition\":\"\""), "favoritePosition invalide");
            AssertSecondEntryIsRefused(Entry(Address2, "Volet", ",\"favoritePosition\":true"), "favoritePosition invalide");
            AssertSecondEntryIsRefused("{\"address\":null,\"name\":\"Volet\"}", "adresse invalide");
            AssertSecondEntryIsRefused(Entry("", "Volet"), "adresse invalide");
            AssertSecondEntryIsRefused("{\"address\":\"" + Address2 + "\",\"name\":null}", "nom absent ou vide");
            AssertSecondEntryIsRefused("{\"address\":\"" + Address2 + "\",\"name\":5}", "nom absent ou vide");
            AssertSecondEntryIsRefused(Entry(Address2, "Volet", ",\"description\":null"), "description invalide");
            AssertSecondEntryIsRefused("{}", "adresse invalide");
            AssertSecondEntryIsRefused("5", "ce n'est pas un objet JSON");
            AssertSecondEntryIsRefused("null", "ce n'est pas un objet JSON");
        }

        /// <summary>
        /// The limit is in bytes, not letters: an accent counts for two. 32 bytes pass, 33 are refused.
        /// </summary>
        [TestMethod]
        public void Name_IsLimitedTo32Utf8Bytes()
        {
            const string ThirtyLetters = "abcdefghijklmnopqrstuvwxyzabcd";

            AssertIsLoaded(Entry(Address1, ThirtyLetters + "ab"));
            AssertIsLoaded(Entry(Address1, ThirtyLetters + "é"));
            AssertSecondEntryIsRefused(Entry(Address2, ThirtyLetters + "abc"), "nom trop long : 33 octets");
            AssertSecondEntryIsRefused(Entry(Address2, ThirtyLetters + "aé"), "nom trop long : 33 octets");
        }

        /// <summary>
        /// With the same address or the same name twice, nobody can tell which entry is right. Both are refused and
        /// named, and the others load.
        /// </summary>
        [TestMethod]
        public void Duplicates_AreAllRefusedAndNamed()
        {
            RecordingStatusDisplay display = new();
            Shutter[] shutters = Load(
                Entry(Address1, "Chambre") + "," + Entry(Address1, "Salon") + "," + Entry(Address2, "Cuisine"),
                display).GetAll();

            Assert.AreEqual(1, shutters.Length);
            Assert.AreEqual("Cuisine", shutters[0].Name);
            Assert.AreEqual(
                "Volet n° 1 « Chambre » refusé : adresse en double.\nVolet n° 2 « Salon » refusé : adresse en double.\n",
                display.AllMessages);

            display = new RecordingStatusDisplay();
            shutters = Load(
                Entry(Address1, "Salon") + "," + Entry(Address2, "salon ") + "," + Entry("0x00124B000000000A", "Cuisine"),
                display).GetAll();

            Assert.AreEqual(1, shutters.Length);
            Assert.AreEqual(
                "Volet n° 1 « Salon » refusé : nom en double.\nVolet n° 2 « salon  » refusé : nom en double.\n",
                display.AllMessages);
        }

        /// <summary>The same address in upper and lower case is still the same shutter.</summary>
        [TestMethod]
        public void Duplicates_IgnoreTheCaseOfTheAddress()
        {
            RecordingStatusDisplay display = new();

            Shutter[] shutters = Load(
                Entry("0x00124B000000000A", "Chambre") + "," + Entry("0x00124b000000000a", "Salon"),
                display).GetAll();

            Assert.AreEqual(0, shutters.Length);
            Assert.AreEqual(2, display.Count);
        }

        /// <summary>Without a file, the device starts with no shutter and says why.</summary>
        [TestMethod]
        public void MissingFile_LoadsNothingAndSaysIt()
        {
            RecordingStatusDisplay display = new();

            Assert.AreEqual(0, LoadText(null, display).GetAll().Length);
            Assert.AreEqual("Configuration absente : aucun volet chargé.\n", display.AllMessages);
        }

        /// <summary>
        /// Broken JSON, an unknown version or a missing list: nothing is loaded, the reason is shown, and the device
        /// does not crash.
        /// </summary>
        [TestMethod]
        public void UnreadableText_LoadsNothingAndSaysIt()
        {
            AssertNothingIsLoaded("", "JSON invalide");
            AssertNothingIsLoaded("   ", "JSON invalide");
            AssertNothingIsLoaded("null", "JSON invalide");
            AssertNothingIsLoaded("abc", "JSON invalide");
            AssertNothingIsLoaded("{\"schemaVersion\":null,\"shutters\":[]}", "schemaVersion");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"shutters\":null}", "la liste « shutters » est absente");
            AssertNothingIsLoaded("[]", "JSON invalide");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"shutters\":[}", "JSON invalide");
            AssertNothingIsLoaded("{}", "schemaVersion");
            AssertNothingIsLoaded("{\"schemaVersion\":2,\"shutters\":[]}", "schemaVersion");
            AssertNothingIsLoaded("{\"schemaVersion\":1}", "la liste « shutters » est absente");
            AssertNothingIsLoaded("{\"schemaVersion\":1,\"shutters\":{}}", "la liste « shutters » est absente");
        }

        /// <summary>
        /// Cuts a valid file at every possible length, as an interrupted copy would. Each time, the device reports it
        /// and carries on.
        /// </summary>
        [TestMethod]
        public void TruncatedText_NeverCrashes()
        {
            string text = "{\"schemaVersion\":1,\"shutters\":[" + Entry(Address1, "Salon", ",\"favoritePosition\":30") + "]}";

            for (int length = 0; length < text.Length; length++)
            {
                AssertNothingIsLoaded(text.Substring(0, length), "JSON invalide");
            }
        }

        /// <summary>
        /// Some Windows editors add an invisible mark at the start of the file. It must not make the file unreadable.
        /// </summary>
        [TestMethod]
        public void ByteOrderMark_IsAccepted()
        {
            RecordingStatusDisplay display = new();

            LoadText("\uFEFF{\"schemaVersion\":1,\"shutters\":[" + Entry(Address1, "Salon") + "]}", display);

            Assert.AreEqual("", display.AllMessages);
        }

        /// <summary>The three shutters of the delivered example file load without any message.</summary>
        [TestMethod]
        public void ExampleFile_IsValid()
        {
            RecordingStatusDisplay display = new();

            Shutter[] shutters = LoadText(ExampleConfiguration.Shutters, display).GetAll();

            Assert.AreEqual("", display.AllMessages);
            Assert.AreEqual(3, shutters.Length);
        }

        /// <summary>
        /// The JSON library cannot read a number beyond 64 bits, so the whole file is refused and not only the wrong
        /// entry. No order leaves and nothing crashes. The script on the PC names the entry before sending.
        /// </summary>
        [TestMethod]
        public void NumberTooBigForTheLibrary_RefusesTheWholeFile()
        {
            AssertNothingIsLoaded(
                "{\"schemaVersion\":1,\"shutters\":[" + Entry(Address1, "Volet", ",\"favoritePosition\":99999999999999999999") + "]}",
                "JSON invalide");
        }

        private static void AssertNothingIsLoaded(string text, string reason)
        {
            RecordingStatusDisplay display = new();

            Assert.AreEqual(0, LoadText(text, display).GetAll().Length, text);
            Assert.AreEqual(1, display.Count, text);
            Assert.IsTrue(display.LastMessage.StartsWith("Configuration illisible, aucun volet chargé : " + reason), display.LastMessage);
        }

        private static void AssertIsLoaded(string entry)
        {
            RecordingStatusDisplay display = new();

            Assert.AreEqual(1, Load(entry, display).GetAll().Length);
            Assert.AreEqual("", display.AllMessages);
        }

        private static void AssertSecondEntryIsRefused(string entry, string reason)
        {
            RecordingStatusDisplay display = new();
            Shutter[] shutters = Load(
                Entry(Address1, "Premier") + "," + entry + "," + Entry("0x00124B0000000003", "Dernier"),
                display).GetAll();

            Assert.AreEqual(2, shutters.Length, entry);
            Assert.AreEqual("Premier", shutters[0].Name);
            Assert.AreEqual("Dernier", shutters[1].Name);
            Assert.AreEqual(1, display.Count, entry);
            Assert.IsTrue(display.LastMessage.StartsWith("Volet n° 2 refusé : " + reason), display.LastMessage);
        }

        private static JsonShutterRepository Load(string entries, RecordingStatusDisplay display)
        {
            return LoadText(
                "{\"$schema\":\"./shutters.schema.json\",\"schemaVersion\":1,\"shutters\":[" + entries + "]}",
                display);
        }

        private static JsonShutterRepository LoadText(string? text, RecordingStatusDisplay display)
        {
            return new JsonShutterRepository(new StubConfigurationSource(text), display);
        }

        private static string Entry(string address, string name, string otherFields = "")
        {
            return "{\"address\":\"" + address + "\",\"name\":\"" + name + "\"" + otherFields + "}";
        }
    }
}
