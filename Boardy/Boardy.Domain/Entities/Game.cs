using Boardy.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Boardy.Domain.Entities;

public class Game
{
    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public string Description { get; private set; }
    public int MinPlayers { get; private set; }
    public int MaxPlayers { get; private set; }
    public GameStatus Status { get; private set; }

    private readonly List<ScoreTemplate> _scoreTemplates = new();
    public IReadOnlyCollection<ScoreTemplate> ScoreTemplates => _scoreTemplates.AsReadOnly();

    public Game(string name, string description, int minPlayers, int maxPlayers, GameStatus status)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        MinPlayers = minPlayers;
        MaxPlayers = maxPlayers;
        Status = status;
    }

    public void AddScoreTemplate(ScoreTemplate template)
    {
        _scoreTemplates.Add(template);
    }

    public bool RemoveScoreTemplate(Guid scoreTemplateId)
    {
        var template = _scoreTemplates.FirstOrDefault(t => t.Id == scoreTemplateId);
        if (template is null)
        {
            return false;
        }

        if (_scoreTemplates.Count <= 1)
        {
            throw new InvalidOperationException("Гра повинна мати хоча б один шаблон підрахунку балів.");
        }

        _scoreTemplates.Remove(template);
        return true;
    }


    public void UpdateDetails(string name, string description, int minPlayers, int maxPlayers)
    {
        Name = name;
        Description = description;
        MinPlayers = minPlayers;
        MaxPlayers = maxPlayers;
    }


    public void ClearScoreTemplates()
    {
        _scoreTemplates.Clear();
    }


    public void ChangeStatus(GameStatus newStatus) 
    {
        Status = newStatus;
    }

}
