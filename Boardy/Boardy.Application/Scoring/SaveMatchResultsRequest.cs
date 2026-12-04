using System;
using System.Collections.Generic;

namespace Boardy.Application.Scoring;

public record SaveMatchResultsRequest(
    Guid ScoreTemplateId,
    List<NewMatchParticipantScoreRequest> ParticipantScores
);

public record NewMatchParticipantScoreRequest(
    Guid PlayerId,
    List<CriterionScoreRequest> CriterionScores
);

public record MatchParticipantScoreRequest(
    Guid ParticipantId,
    List<CriterionScoreRequest> CriterionScores
);

public record CriterionScoreRequest(Guid CriterionId, int Score);