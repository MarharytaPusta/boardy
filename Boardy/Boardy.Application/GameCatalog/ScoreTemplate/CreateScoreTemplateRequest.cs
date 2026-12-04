using System.Collections.Generic;

namespace Boardy.Application.GameCatalog.ScoreTemplate
{
    public record CriterionDto(string Name, bool IsNegative, Guid? Id = null);
    public record CreateScoreTemplateRequest(Guid GameId, string TemplateName, List<CriterionDto> Criteria);
}