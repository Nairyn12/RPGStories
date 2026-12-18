EXTERNAL has_item(itemId, amount)
EXTERNAL quest_state(questId)
EXTERNAL quest_stage(questId)
EXTERNAL stat(statName)
EXTERNAL has_flag(flagId)
EXTERNAL is_equipped(itemId)

-> healer_start

== healer_start ==
{
- has_flag("healer_dead"):
    -> END
- has_flag("child_healed") and not has_flag("healer_rewarded"):
    -> healer_reward
- has_flag("healer_returned") and not has_flag("child_healed") and quest_state("main_find_healer") == 1:
    -> healer_heal_child
- quest_state("main_find_healer") == 1 and quest_stage("main_find_healer") >= 3 and not has_flag("healer_returned"):
    -> healer_return_to_village
- quest_state("main_find_healer") == 1 and quest_stage("main_find_healer") >= 2 and not has_flag("healer_found"):
    -> healer_found
- quest_state("main_find_healer") == 3:
    -> healer_after
- else:
    -> healer_idle
}

== healer_idle ==
Я молюсь Ушконгу о защите. Что тебе нужно, путник?
-> END

== healer_found ==
Ты... служитель Темиоса? Я скрываюсь здесь от Гниды. Он сошёл с ума и винит меня в смерти Паскуды. # report_talk:healer:found # set_flag:healer_found
* [Почему он хочет мести?]
    Я лечил Паскуду, но лечение убило его. Гнида считает меня виновным.
    -> healer_found
* [Пойдём в деревню, там болен ребёнок]
    Я согласен. Идём, я вылечу мальчика. # set_flag:healer_returned # report_event:healer_returned
    -> END
* [Я вернусь позже]
    Только не говори Гниде, где я.
    -> END
-> END

== healer_return_to_village ==
Я готов вернуться в деревню и вылечить мальчика.
* [Идём в деревню]
    Спасибо. Я вылечу его. # set_flag:healer_returned # report_event:healer_returned
    -> END
* [Позже]
    Я буду ждать здесь.
    -> END
-> END

== healer_heal_child ==
Мальчик... Я сделаю всё, что смогу. # set_flag:child_healed # report_event:child_healed
Ребёнок скоро поправится. Спасибо тебе, путник.
-> END

== healer_reward ==
Возьми это кольцо, оно укрепит твоё здоровье. # give_item:ring_health_2:1 # set_flag:healer_rewarded
{
- not has_flag("gnida_defeated") and not has_flag("gnida_deceived") and not has_flag("gnida_side_completed") and not has_flag("gnida_death_scroll_given"):
    У меня есть для тебя дар от Ушконга — свиток смерти. Он убьёт любого, кроме нежити. # give_item:scroll_death:1 # set_flag:gnida_death_scroll_given
}
-> END

== healer_after ==
Ребёнок поправляется. Спасибо тебе.
-> END

== gnida_start ==
{
- has_flag("gnida_side_completed"):
    -> gnida_after
- has_flag("healer_killed"):
    -> gnida_regret
- is_equipped("healer_robe"):
    -> gnida_robe
- is_equipped("paskuda_jacket"):
    -> gnida_jacket
- has_flag("gnida_defeated"):
    -> END
- else:
    -> gnida_mad
}

== gnida_mad ==
Паскуда... знахарь — лжец... я отомщу...
* [Напасть]
    -> gnida_attack
* [Отступить]
    -> END
-> END

== gnida_attack ==
Ты заодно с ним? Тогда ты тоже умрёшь! # set_flag:gnida_attack_started
-> END

== gnida_robe ==
Ты убил моего друга, теперь я убью тебя!
-> END

== gnida_jacket ==
Нет... этого не может быть... ты же мёртв... я пришёл убить того, кто убил тебя...
* [Напасть, пока он растерян]
    Прости, Паскуда... # set_flag:gnida_defeated # set_flag:gnida_deceived # report_event:gnida_defeated
    -> END
* [Уйти]
    -> END
-> END

== gnida_regret ==
{ quest_state("main_find_healer") == 1:
    Ты... убил его? Я так хотел мести, что перестал слышать себя... Прости. Паскуда не вернётся. # complete_quest:main_find_healer:gnida_side # set_flag:gnida_side_completed # set_flag:gnida_regret
    -> END
}
Он мёртв... Я пришёл мстить, но теперь не знаю, зачем. # set_flag:gnida_side_completed # set_flag:gnida_regret
-> END

== gnida_after ==
Я всё ещё не верю, что он мёртв. Но месть не вернула Паскуду.
-> END

== peasant_start ==
{
- quest_state("side_sheep_case") == 3:
    -> peasant_done
- quest_state("side_sheep_case") == 2:
    -> peasant_turnin
- quest_state("side_sheep_case") == 1:
    -> peasant_waiting
- else:
    -> peasant_offer
}

== peasant_offer ==
Кто-то зарезал мою овцу! Охотник клянётся, что не он. Разберись, будь добр. # start_quest:side_sheep_case
-> END

== peasant_waiting ==
Осмотри загон с овцой и поищи следы у лагеря Гниды.
-> END

== peasant_turnin ==
Ты выяснил, кто это сделал?
* [Да, это не охотник. Следы ведут к лагерю Гниды.]
    Вот как... Спасибо, что снял подозрение с охотника. # turn_in_quest:side_sheep_case # set_flag:sheep_case_solved
    -> END
* [Пока нет]
    -> END
-> END

== peasant_done ==
Спасибо, что разобрался с овцой.
-> END

== hunter_start ==
{
- quest_state("side_hunting_knife") == 0:
    -> hunter_knife_offer
- quest_state("side_hunting_knife") == 2:
    -> hunter_knife_return
- quest_state("side_sheep_case") == 3 and quest_state("side_hunting_knife") == 3 and quest_state("side_wolf_hunt") == 0:
    -> hunter_wolf_talk
- quest_state("side_wolf_hunt") == 3:
    -> hunter_wolf_done
- else:
    -> hunter_idle
}

== hunter_idle ==
Охота — дело нехитрое, если знать лес.
-> END

== hunter_knife_offer ==
Что тебе нужно, путник?
* [Ты потерял что-то на болоте?]
    Да, охотничий нож. Болото там, за Рощей. Если найдёшь — верни, я подскажу кое-что о скалах. # start_quest:side_hunting_knife
    -> END
* [Позже]
    -> END
-> END

== hunter_knife_return ==
Ты нашёл мой нож?
* [Вернуть охотничий нож]
    Спасибо! На склоне скал есть уступ — если умеешь лазать, сможешь пролезть в Рощу. # take_item:hunting_knife:1 # turn_in_quest:side_hunting_knife # set_flag:climb_path_known
    -> END
* [Позже]
    -> END
-> END

== hunter_wolf_talk ==
Волки в Глухом лесу совсем осмелели. Но мы не солдаты...
* {stat("Charisma") >= 3} [Убедить охотников и пойти с ними]
    Мы с тобой! # start_quest:side_wolf_hunt # set_flag:hunters_survived # report_event:wolf_hunt_resolved # turn_in_quest:side_wolf_hunt
    -> END
* {stat("Charisma") >= 3} [Пойти с ними, но прикрывать друг друга]
    Идём, но держимся вместе. # start_quest:side_wolf_hunt # set_flag:hunter_wounded # report_event:wolf_hunt_resolved # turn_in_quest:side_wolf_hunt
    -> END
* {stat("Charisma") >= 3} [Пусть идут сами]
    Мы попробуем... # start_quest:side_wolf_hunt # set_flag:hunter_dead # report_event:wolf_hunt_resolved # turn_in_quest:side_wolf_hunt
    -> END
* {stat("Charisma") < 3} [Уйти]
    Сначала докажи, что тебе можно доверять. Да и харизмы тебе не хватает.
    -> END
-> END

== hunter_wolf_done ==
После той охоты в лесу стало спокойнее.
-> END
