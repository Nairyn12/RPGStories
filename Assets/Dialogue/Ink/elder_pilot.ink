EXTERNAL quest_state(questId)
EXTERNAL reputation(factionId)

-> greeting

== greeting ==
{
- reputation("village") <= -10:
    -> hostile
- quest_state("test_quest") == 3:
    -> completed
- quest_state("test_quest") == 2:
    -> ready
- quest_state("test_quest") == 1:
    -> active
- reputation("village") >= 10:
    -> trusted
- else:
    -> offer
}

== hostile ==
И ты посмел снова сюда явиться? После того, что сделал?
-> END

== completed ==
Спасибо! Деревня тебя не забудет.
-> END

== ready ==
Ты уже разобрался с волком?
* [Да, волк мёртв.]
    Спасибо! # turn_in_quest:test_quest
    -> END
* [Пока нет]
    Ждём, когда разберёшься!
    -> END
-> END

== active ==
Ты уже разобрался с волком?
* [Пока нет]
    Ждём, когда разберёшься!
    -> END
-> END

== trusted ==
Приветствую тебя, наш спаситель! # start_quest:test_quest
-> END

== offer ==
Приветствую, служитель Темиоса. У нас беда..
* [Я найду его!]
    Спасибо тебе! # start_quest:test_quest # modify_reputation:village:10
    -> END
* [Сами ищите своего старика!]
    Не рады мы тебе! # modify_reputation:village:-10
    -> END
-> END
