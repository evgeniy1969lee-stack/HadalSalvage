// [DEV2-TEMP] Временная заглушка контракта экономики: SubmarineEconomyService от Dev 1 пока нет ни в проекте, ни на origin.
// Dev 1: SubmarineEconomyService (Economy/) реализует ISubmarineEconomy (или напиши тонкий адаптер). Терминал подлодки
// (Hadal.UI.SubmarineTerminalUI) знает только эти типы. Сигнатуры придуманы Dev 2 — правь вместе, контракт общий.
using System;
using System.Collections.Generic;

namespace HadalSalvage.Core
{
    public enum EconomyEntryState
    {
        /// <summary>Можно взять или купить (хватит ли денег, терминал проверяет сам по <see cref="EconomyEntry.Cost"/>).</summary>
        Available,
        /// <summary>Уже действует: контракт принят, страховка куплена, сектор выбран.</summary>
        Active,
        /// <summary>Закрыто (не открыт сектор, нет предыдущего уровня). Причина — в <see cref="EconomyEntry.Note"/>.</summary>
        Locked,
        /// <summary>Апгрейд прокачан до конца.</summary>
        Maxed
    }

    /// <summary>Одна строка терминала: контракт, товар, страховой план, апгрейд или сектор.</summary>
    public readonly struct EconomyEntry
    {
        public readonly string Id;
        public readonly string Title;
        /// <summary>Описание: условия контракта, эффект апгрейда («Ур. 2/4: баллон 180 с»), глубина и опасность сектора.</summary>
        public readonly string Details;
        /// <summary>Цена в кредитах; у контракта — награда; 0 — бесплатно.</summary>
        public readonly int Cost;
        public readonly EconomyEntryState State;
        /// <summary>Короткая пометка: причина блокировки, «в рюкзаке: 2», «штраф при провале 300».</summary>
        public readonly string Note;

        public EconomyEntry(string id, string title, string details, int cost, EconomyEntryState state, string note = null)
        {
            Id = id; Title = title; Details = details; Cost = cost; State = state; Note = note;
        }
    }

    /// <summary>Экономика хаба-подлодки между вылазками. Все методы-действия возвращают текст для строки статуса терминала.</summary>
    public interface ISubmarineEconomy
    {
        int Credits { get; }

        /// <summary>Любое изменение: деньги, списки, выбранный сектор.</summary>
        event Action Changed;

        IReadOnlyList<EconomyEntry> Contracts { get; }
        IReadOnlyList<EconomyEntry> ShopItems { get; }
        IReadOnlyList<EconomyEntry> InsurancePlans { get; }
        IReadOnlyList<EconomyEntry> Upgrades { get; }
        IReadOnlyList<EconomyEntry> Sectors { get; }

        bool AcceptContract(string id, out string message);
        bool BuyItem(string id, out string message);
        bool BuyInsurance(string id, out string message);
        bool BuyUpgrade(string id, out string message);
        bool SelectSector(string id, out string message);

        /// <summary>Можно ли начать спуск (выбран сектор, принят контракт...). reason — что мешает.</summary>
        bool CanDive(out string reason);

        /// <summary>Начать спуск: загрузка сектора — забота реализации Dev 1.</summary>
        void Dive();
    }
}
