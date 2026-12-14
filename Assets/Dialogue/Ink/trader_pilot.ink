EXTERNAL has_item(itemId, amount)
EXTERNAL quest_state(questId)
EXTERNAL has_flag(flagId)

-> greeting

== greeting ==
{has_flag("trader_greeted"): Снова здравствуй. Что тебе нужно? | Добро пожаловать в лавку, путник. Что тебе нужно?} # set_flag:trader_greeted
* [Торговать]
    Сейчас покажу, что есть на прилавке. # start_trade
    -> END
* {quest_state("side_herbs_trader") == 0} [Спросить о редких травах]
    Мне нужна трава из Священной Рощи. Принесёшь — хорошо заплачу, выбирай: лук, меч или свиток заморозки. # start_quest:side_herbs_trader
    -> END
* {quest_state("side_herbs_trader") == 2 and has_item("grove_herb", 1)} [Отдать траву из Священной Рощи]
    -> reward
* {quest_state("side_herbs_trader") == 3} [О травах]
    Спасибо за траву! Заходи ещё.
    -> END
* {has_item("gold", 1)} [У меня есть золото]
    Вижу, с деньгами у тебя порядок.
    -> END
* [Просто мимо]
    Заходи ещё.
    -> END
-> END

== reward ==
Вот она, та самая трава! Чем платить будем? # take_item:grove_herb:1 # turn_in_quest:side_herbs_trader
* [Лук]
    Держи лук. # give_item:hunting_bow:1
    -> END
* [Меч]
    Держи меч. # give_item:test_sword:1
    -> END
* [Свиток заморозки]
    Держи свиток. # give_item:scroll_frost:1
    -> END
-> END
