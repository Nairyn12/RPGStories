using Game.RPG;
using NUnit.Framework;

namespace Game.RPG.Tests
{
    public class QuestValidatorTests
    {
        [Test]
        public void ValidateAll_ProjectQuests_HasNoErrors()
        {
            var result = QuestValidator.ValidateAll();

            Assert.IsTrue(result.IsValid, result.ToString());
            Assert.AreEqual(0, result.Warnings.Count, result.ToString());
        }
    }
}
