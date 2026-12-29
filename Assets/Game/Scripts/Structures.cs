using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    // New kinds go to the end: the number is saved and is an index of the prefab.
    public enum Structure : byte
    {
        Campfire, Tent, Bench, Smelter, Kettle, Depot, Beacon, Banner, WoodWall, StoneWall, Gate, Spikes, Turret, Torch, Anvil, RuneTable, Target, Dummy, Library,
    }

    /// <summary>Something built where the player wanted. Saved and sent over the network as it is.</summary>
    [Serializable]
    public struct Placed : INetworkSerializeByMemcpy, IEquatable<Placed>
    {
        public int Id;
        public Structure Type;
        public Vector3 Position;
        public float Yaw;
        public bool Built;
        public int Hits;
        public float Health;

        public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);

        public bool Equals(Placed o) => Id == o.Id && Type == o.Type && Position == o.Position && Yaw == o.Yaw && Built == o.Built && Hits == o.Hits && Health == o.Health;
        public override bool Equals(object other) => other is Placed p && Equals(p);
        public override int GetHashCode() => Id;
    }

    public class StructureInfo
    {
        public string Title, Use;
        public Bundle Cost;
        public int Hits = 3;       // hammer blows to finish
        public float Health = 80f;
        public Vector3 Size;       // of the collider
        public bool Wall;          // sticks to other walls
    }

    public static class Constructions
    {
        public const int Limit = 90;

        static readonly StructureInfo[] Table =
        {
            new() { Title = "Костёр", Use = "Лечит всех рядом", Cost = new(wood: 6, stone: 4), Size = new(1.2f, 0.5f, 1.2f) },
            new() { Title = "Палатка", Use = "Точка возрождения и +1 место для жителя", Cost = new(wood: 8, fiber: 6), Hits = 4, Size = new(2f, 1.6f, 2.4f) },
            new() { Title = "Верстак", Use = "Пилит дерево на доски", Cost = new(wood: 10, stone: 2), Size = new(1.8f, 0.95f, 0.8f) },
            new() { Title = "Плавильня", Use = "Жжёт уголь, плавит железо и сталь", Cost = new(wood: 4, stone: 20), Hits = 6, Health = 160f, Size = new(1.6f, 2f, 1.6f) },
            new() { Title = "Котёл", Use = "Похлёбка: лечит, 5 минут быстрее копится энергия", Cost = new(ore: 6, wood: 4, stone: 4), Size = new(1.1f, 1.1f, 1.1f) },
            new() { Title = "Склад", Use = "Жители несут добычу сюда.\nСтавь ближе к лесу и жилам", Cost = new(wood: 15), Hits = 4, Size = new(2f, 1.2f, 1.4f) },
            new() { Title = "Маяк", Use = "На свет чаще приходят странники", Cost = new(wood: 10, essence: 8, stone: 12), Hits = 6, Size = new(1.2f, 3f, 1.2f) },
            new() { Title = "Знамя", Use = "Поднимает настроение всем, до трёх знамён", Cost = new(wood: 4, hide: 3), Hits = 2, Size = new(0.4f, 2.6f, 0.4f) },
            new() { Title = "Бревенчатая стена", Use = "Держит мобов. Стены липнут друг к другу", Cost = new(wood: 5), Hits = 2, Health = 120f, Size = new(2f, 2.2f, 0.4f), Wall = true },
            new() { Title = "Каменная стена", Use = "Втрое крепче дерева", Cost = new(stone: 8), Health = 360f, Size = new(2f, 2.3f, 0.6f), Wall = true },
            new() { Title = "Проход", Use = "Арка в стене", Cost = new(wood: 6), Hits = 2, Health = 120f, Size = new(2f, 2.6f, 0.4f), Wall = true },
            new() { Title = "Колья", Use = "Ранят мобов, которые идут рядом", Cost = new(wood: 6), Hits = 2, Size = new(1.8f, 0.8f, 0.6f) },
            new() { Title = "Самострел", Use = "Сам стреляет по мобам", Cost = new(wood: 8, iron: 2, plank: 6), Hits = 5, Health = 100f, Size = new(0.9f, 1.6f, 0.9f) },
            new() { Title = "Факел", Use = "Светит и отпугивает ночных мобов", Cost = new(wood: 2, fiber: 1), Hits = 1, Health = 30f, Size = new(0.25f, 1.7f, 0.25f) },
            new() { Title = "Наковальня", Use = "Куёт оружие и инструменты из бронзы, железа и стали", Cost = new(wood: 6, stone: 10, bronze: 4), Hits = 5, Health = 160f, Size = new(1.6f, 1.1f, 0.9f) },
            new() { Title = "Стол рун", Use = "Накладывает стихии на оружие", Cost = new(essence: 10, crystal: 2, plank: 10), Hits = 5, Size = new(1.8f, 0.9f, 0.8f) },
            new() { Title = "Мишень", Use = "Стреляй и колдуй снарядами: опыт стрельбы и магии.\nВ центр - вчетверо больше", Cost = new(wood: 6, fiber: 3), Hits = 2, Size = new(1.2f, 1.9f, 0.5f) },
            new() { Title = "Чучело", Use = "Бей оружием: опыт боя и мастерство без риска", Cost = new(wood: 5, fiber: 4), Hits = 2, Size = new(0.8f, 1.9f, 0.7f) },
            new() { Title = "Книжная полка", Use = "Читай книги: опыт любой ветки раз в 3 минуты", Cost = new(plank: 8, essence: 4, hide: 2), Hits = 4, Size = new(1.6f, 2.1f, 0.6f) },
        };

        public static readonly int Count = Table.Length;
        public static StructureInfo Info(Structure type) => Table[(int)type];
    }
}
