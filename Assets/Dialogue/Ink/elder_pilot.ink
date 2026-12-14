EXTERNAL quest_state(questId)
EXTERNAL quest_stage(questId)
EXTERNAL reputation(factionId)
EXTERNAL has_flag(flagId)

-> greeting

== greeting ==
{
- has_flag("healer_killed"):
    -> tragedy
- has_flag("child_healed") and not has_flag("elder_rewarded"):
    -> final_reward
- quest_state("main_find_healer") == 3:
    -> after_completed
- quest_state("main_find_healer") == 4:
    -> after_failed
- quest_state("main_find_healer") == 1:
    -> active
- reputation("village") <= -10:
    -> hostile
- else:
    -> intro
}

== intro ==
Приветствую, служителя Темиоса. У нас беда: пропал наш знахарь, а в деревне заболел мальчик. # start_quest:main_find_healer # report_talk:elder:missing_healer
Он уходил молиться в Священную Рощу, но врата заперты — там какой-то вооружённый безумец. Говорят, он твердит про Паскуду и месть.
Может, знахарь ушёл в Глухой лес за травами? Но там волки...
* [Я найду знахаря]
    Спасибо тебе! Ступай к лесу, к вратам Рощи или на болото.
    -> END
* [Сами ищите своего старика!]
    Не рады мы тебе! # modify_reputation:village:-10
    -> END
-> END

== active ==
{ quest_stage("main_find_healer") == 2:
    Знахарь всё ещё не найден. Загляни в Рощу, к вратам или на болото.
}
{ quest_stage("main_find_healer") == 3:
    Ты нашёл знахаря? Уговори его вернуться в деревню — мальчик совсем плох.
}
{ quest_stage("main_find_healer") == 4:
    Скорее приведи знахаря в деревню, он должен вылечить ребёнка.
}
-> END

== final_reward ==
Знахарь вернулся и вылечил мальчика. Спасибо тебе, путник!
* [Выслушать благодарность]
    {
    - not has_flag("hunter_wounded") and not has_flag("hunter_dead"):
        -> reward_full
    - has_flag("hunter_wounded") and not has_flag("hunter_dead"):
        -> reward_wounded
    - else:
        -> reward_dead
    }
-> END

== reward_full ==
Вот тебе горсть монет и щит. Деревня тебя не забудет. # give_item:gold:15 # give_item:wooden_shield:1 # set_flag:elder_rewarded
-> END

== reward_wounded ==
Вот тебе монеты. Охотник ранен, но жив — спасибо, что не бросил нас. # give_item:gold:10 # set_flag:elder_rewarded
-> END

== reward_dead ==
Вот тебе монеты... Охотник не вернулся. # give_item:gold:5 # set_flag:elder_rewarded
-> END

== after_completed ==
Спасибо, что спас деревню. Ребёнок идёт на поправку.
-> END

== after_failed ==
Ты подвёл нас, путник.
-> END

== hostile ==
И ты посмел снова сюда явиться? После того, что сделал?
-> END

== tragedy ==
Ты... убил знахаря? Уходи. Деревня не забудет этого.
-> END
