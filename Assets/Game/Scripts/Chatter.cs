using System.Collections.Generic;
using Random = UnityEngine.Random;

namespace Guild
{
    /// <summary>What villagers say. Lines depend on mood, friendship, trait, work and news.</summary>
    public static class Chatter
    {
        static readonly Dictionary<Trait, string[]> ByTrait = new()
        {
            [Trait.Brave] = new[] { "Ну где там твои мобы? Руки чешутся", "Кто-то должен идти первым. Пусть это буду я" },
            [Trait.Hardy] = new[] { "Меня телега переехала. Телегу жалко", "Синяки? Это просто узор такой" },
            [Trait.Diligent] = new[] { "Я на минутку, у меня там дело стоит", "Если все сделают чуть-чуть, выйдет много" },
            [Trait.Lazy] = new[] { "Я не сплю, я берегу силы", "Работа не волк, а волк из портала" },
            [Trait.Clever] = new[] { "Ты замечал, что скелеты боятся тяжёлых ударов?", "Призраков оружие почти не берёт, нужна магия" },
            [Trait.Glutton] = new[] { "А обед скоро?", "На сытый желудок я и громилу уложу" },
            [Trait.Cheerful] = new[] { "Знаешь, почему гоблин не стучит? Ему портал открыли!", "Хороший день, чтобы не умереть!" },
        };

        static readonly string[] Tips =
        {
            "Подними оружие в последний миг перед ударом: моб сам потеряет равновесие",
            "Щитоносца обходи сзади или бей топором", "Подрывника убей издали, а лучше рядом с его друзьями",
            "Камень колосса почти не берёт сталь. Лови его после удара", "Лича прикрывают скелеты, не давай ему их звать",
            "Шаман лечит своих. Начни с него", "Два касания льдом подряд, и моб замёрзнет",
            "Подержи замах: когда клинок засветится, бей. Увидишь", "Слизень делится надвое. Бей по площади",
            "Поставь склад у леса: меньше ходить, больше дров", "Кабан мирный, пока его не тронешь", "Факелы у ворот отпугивают ночных гостей",
        };

        /// <summary>Said to nobody, while passing by or working.</summary>
        public static string Aside(Villager v)
        {
            if (v.Mood < 30) return Any("Живот к спине прилип...", "Уйду я отсюда. Вот поем и уйду");
            if (Daylight.IsNight) return Any("Звёзды сегодня яркие", "Тихо... Слишком тихо", "Посидеть бы у костра");
            return v.Work switch
            {
                Work.Woodcutter => Any("Поберегись!", "Ещё бревно, и обед", "Этот дуб старше меня. Это сосна? Ну и ладно"),
                Work.Miner => Any("Жила хорошая пошла", "Спина отвалится раньше камня", "Блестит! А, нет, показалось"),
                Work.Forager => Any("Этот гриб точно съедобный?", "Ягодку в корзину, ягодку мне"),
                Work.Builder => Any("Криво? Это задумка такая", "Где мой третий гвоздь?", "Крепко стоит. Наверное"),
                Work.Guard => Any("Всё спокойно", "Кто идёт? А, это ты", "Смотрю в оба"),
                Work.Smelter => Any("Жарко у печи", "Железо любит терпение"),
                Work.Farmer => Any("Дождика бы", "Растёт, родимая"),
                Work.Scholar => Any("Любопытная руна...", "Не трогай, оно светится"),
                _ => Any("Хорошо тут стало", "Чем бы заняться?", "Слышал, за стеной волки воют"),
            };
        }

        static string Any(params string[] lines) => lines[Random.Range(0, lines.Length)];

        public static string Greeting(Villager v)
        {
            if (v.State == VillagerState.Guest) return Any("Долго я шёл. Найдётся миска супа и крыша?", "Говорят, вы портал держите. Можно к вам?");
            if (v.State == VillagerState.Wounded) return Any("Ох... Я скоро встану", "Видел бы ты того моба");
            if (!v.Awakened) return Any("Говорят, в каждом спит сила. Вот бы проверить", "Я пока никто. Но это пока");
            if (v.Mood < 30) return Any("Мы голодаем, командир", "Мне здесь не нравится. Поговорим позже");
            if (v.Bond >= Rules.RescueBond) return Any("Друг! Если упадёшь в подземелье, я тебя вытащу", "За тобой хоть в портал ранга S");
            if (v.State == VillagerState.Squad) return Any("Я готов, веди", "Оружие наточено");
            return Any("Здравствуй, командир", "Рад тебя видеть", "Чем помочь?");
        }

        public static string Line(Villager v)
        {
            if (World.Instance != null && World.Instance.Portal.Value == PortalState.Breach) return "Не время болтать, они лезут!";
            return Random.value < 0.5f ? Any(ByTrait[v.Trait]) : Any(Tips);
        }

        public static string Thanks(Villager v) => v.Trait == Trait.Glutton ? "Ты лучший командир на свете!" : Any("Спасибо! Вкусно", "Ого, это мне?", "Я это запомню");
    }
}
