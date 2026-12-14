VAR asked_about_work = false

-> greeting

== greeting ==
Добро пожаловать в лавку, путник. Что тебе нужно?
* [Торговать]
    Сейчас покажу, что есть на прилавке. # start_trade
    -> END
* {not asked_about_work} [Есть работа?]
    ~ asked_about_work = true
    Есть одно дельце: волк задрал овцу у околицы. # start_quest:test_quest
    -> work_offer
* [Просто мимо]
    Заходи ещё.
    -> END

== work_offer ==
* [Я возьмусь]
    Вот и славно. Ступай к лесу.
    -> END
* [Мне не до этого]
    Как знаешь. Захочешь — возвращайся.
    -> END
