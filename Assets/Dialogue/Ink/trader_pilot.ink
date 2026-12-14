VAR asked_about_work = false

EXTERNAL has_item(itemId, amount)
EXTERNAL item_count(itemId)
EXTERNAL quest_state(questId)
EXTERNAL stat(statName)
EXTERNAL skill(skillId)
EXTERNAL reputation(factionId)
EXTERNAL npc_reputation()
EXTERNAL has_flag(flagId)

-> greeting

== greeting ==
{has_flag("trader_greeted"): Снова здравствуй. Что тебе нужно? | Добро пожаловать в лавку, путник. Что тебе нужно?} # set_flag:trader_greeted
* [Торговать]
    Сейчас покажу, что есть на прилавке. # start_trade
    -> END
* {has_item("gold", 1)} [У меня есть золото]
    Вижу, с деньгами у тебя порядок.
    -> END
* {not asked_about_work and quest_state("test_quest") == 0 and stat("Charisma") >= 0 and reputation("village") >= -100} [Есть работа?]
    ~ asked_about_work = true
    Есть одно дельце: волк задрал овцу у околицы. # start_quest:test_quest
    -> work_offer
* [Просто мимо]
    Заходи ещё.
    -> END
-> END

== work_offer ==
* [Я возьмусь]
    Вот и славно. Ступай к лесу.
    -> END
* [Мне не до этого]
    Как знаешь. Захочешь — возвращайся.
    -> END
-> END
