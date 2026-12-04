using System;
using System.Collections.Generic;

namespace Boardy.Domain.Entities
{
    public class ScoreTemplate
    {
        public Guid Id { get; private set; }
        public string Name { get; private set; }

        private readonly List<ScoreCriterion> _criteria = new();
        public IReadOnlyCollection<ScoreCriterion> Criteria => _criteria.AsReadOnly();

        public ScoreTemplate(string name)
        {
            Id = Guid.NewGuid();
            Name = name.Trim();
        }

        private ScoreTemplate() { Name = string.Empty; }

        public void AddCriterion(ScoreCriterion criterion)
        {
            criterion.SetOrder(_criteria.Count);
            _criteria.Add(criterion);
        }

        public void UpdateName(string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
                throw new ArgumentException("Назва шаблону не може бути порожньою.", nameof(newName));

            Name = newName;
        }

        public void UpdateCriteria(IEnumerable<(Guid? Id, string Name, bool IsNegative)> updatedCriteria)
        {
            var criteriaList = updatedCriteria.ToList();
            var incomingIds = criteriaList
                .Where(c => c.Id.HasValue)
                .Select(c => c.Id!.Value)
                .ToHashSet();

            _criteria.RemoveAll(existing => !incomingIds.Contains(existing.Id));

            for (int i = 0; i < criteriaList.Count; i++)
            {
                var (id, name, isNegative) = criteriaList[i];

                if (id.HasValue)
                {
                    var existing = _criteria.FirstOrDefault(c => c.Id == id.Value)
                        ?? throw new InvalidOperationException($"Критерій з ідентифікатором {id.Value} не знайдено в шаблоні.");

                    existing.Update(name, isNegative);
                    existing.SetOrder(i);
                }
                else
                {
                    var newCriterion = new ScoreCriterion(name, isNegative);
                    newCriterion.SetOrder(i);
                    _criteria.Add(newCriterion);
                }
            }
        }

        public void ClearCriteria()
        {
            _criteria.Clear();
        }
    }
}