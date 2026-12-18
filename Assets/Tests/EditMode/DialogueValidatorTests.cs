using System.Collections.Generic;
using Game.RPG;
using NUnit.Framework;

namespace Game.RPG.Tests
{
    public class DialogueValidatorTests
    {
        private HashSet<string> _commands;
        private HashSet<string> _quests;
        private HashSet<string> _items;
        private HashSet<string> _factions;

        [SetUp]
        public void SetUp()
        {
            _commands = new HashSet<string>(DialogueApi.BuiltInCommands);
            _quests = new HashSet<string> { "test_quest" };
            _items = new HashSet<string> { "gold" };
            _factions = new HashSet<string> { "village" };
        }

        private DialogueValidationResult Validate(string tag)
        {
            var result = new DialogueValidationResult();
            DialogueValidator.ValidateTag("test.ink", 1, tag, _commands, _quests, _items, _factions, result);
            return result;
        }

        [Test]
        public void ValidateAll_ProjectInkFiles_HasNoErrors()
        {
            var result = DialogueValidator.ValidateAll();

            Assert.IsTrue(result.IsValid, result.ToString());
            Assert.AreEqual(0, result.Warnings.Count, result.ToString());
        }

        [Test]
        public void ValidateTag_ValidCommands_HaveNoErrors()
        {
            Assert.IsTrue(Validate("start_quest:test_quest").IsValid, "start_quest с существующим квестом должен быть валиден.");
            Assert.IsTrue(Validate("turn_in_quest:test_quest").IsValid, "turn_in_quest с существующим квестом должен быть валиден.");
            Assert.IsTrue(Validate("give_item:gold:2").IsValid, "give_item с существующим предметом должен быть валиден.");
            Assert.IsTrue(Validate("modify_reputation:village:-10").IsValid, "modify_reputation с существующей фракцией должен быть валиден.");
            Assert.IsTrue(Validate("set_flag:trader_greeted").IsValid, "set_flag с непустым ID должен быть валиден.");
            Assert.IsTrue(Validate("start_trade").IsValid, "start_trade не требует аргументов.");
            Assert.IsTrue(Validate("end_dialogue").IsValid, "end_dialogue не требует аргументов.");
        }

        [Test]
        public void ValidateTag_QuestFlowCommands_HaveNoErrors()
        {
            _quests.Add("main_find_healer");

            Assert.IsTrue(Validate("report_talk:elder:missing_healer").IsValid, "report_talk с NPC и темой должен быть валиден.");
            Assert.IsTrue(Validate("report_event:healer_returned").IsValid, "report_event с ID события должен быть валиден.");
            Assert.IsTrue(Validate("report_location:sacred_grove").IsValid, "report_location с ID локации должен быть валиден.");
            Assert.IsTrue(Validate("report_interact:grove_altar").IsValid, "report_interact с ID объекта должен быть валиден.");
            Assert.IsTrue(Validate("complete_quest:main_find_healer:gnida_side").IsValid, "complete_quest с исходом должен быть валиден.");
            Assert.IsTrue(Validate("fail_quest:test_quest").IsValid, "fail_quest с существующим квестом должен быть валиден.");
            Assert.IsTrue(Validate("abandon_quest:test_quest").IsValid, "abandon_quest с существующим квестом должен быть валиден.");
        }

        [Test]
        public void ValidateTag_ReportTalkWithoutTopic_AddsError()
        {
            var result = Validate("report_talk:elder");

            Assert.IsFalse(result.IsValid, "report_talk без темы должен считаться ошибкой.");
            StringAssert.Contains("ждёт аргументов 2", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_CompleteQuestUnknownQuest_AddsError()
        {
            var result = Validate("complete_quest:missing_quest:gnida_side");

            Assert.IsFalse(result.IsValid, "complete_quest с неизвестным квестом должен считаться ошибкой.");
            StringAssert.Contains("missing_quest", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_UnknownCommand_AddsError()
        {
            var result = Validate("dance");

            Assert.IsFalse(result.IsValid, "Неизвестная команда должна считаться ошибкой.");
            StringAssert.Contains("неизвестная команда 'dance'", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_UnknownQuest_AddsError()
        {
            var result = Validate("start_quest:missing_quest");

            Assert.IsFalse(result.IsValid, "Несуществующий квест должен считаться ошибкой.");
            StringAssert.Contains("missing_quest", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_UnknownItem_AddsError()
        {
            var result = Validate("give_item:missing_item:1");

            Assert.IsFalse(result.IsValid, "Несуществующий предмет должен считаться ошибкой.");
            StringAssert.Contains("missing_item", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_UnknownFaction_AddsError()
        {
            var result = Validate("modify_reputation:missing_faction:1");

            Assert.IsFalse(result.IsValid, "Несуществующая фракция должна считаться ошибкой.");
            StringAssert.Contains("missing_faction", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_WrongArgumentCount_AddsError()
        {
            var result = Validate("give_item:gold");

            Assert.IsFalse(result.IsValid, "Недостаток аргументов должен считаться ошибкой.");
            StringAssert.Contains("ждёт аргументов 2", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_NonPositiveItemAmount_AddsError()
        {
            var result = Validate("give_item:gold:0");

            Assert.IsFalse(result.IsValid, "Нулевое количество предмета должно считаться ошибкой.");
            StringAssert.Contains("положительным числом", result.Errors[0]);
        }

        [Test]
        public void ValidateTag_NonNumericReputationDelta_AddsError()
        {
            var result = Validate("modify_reputation:village:много");

            Assert.IsFalse(result.IsValid, "Нечисловое изменение репутации должно считаться ошибкой.");
            StringAssert.Contains("не число", result.Errors[0]);
        }
    }
}
