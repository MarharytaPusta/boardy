using System;
using System.Collections.Generic;

namespace Boardy.Application.Statistics;

public record GameCriterionStatisticsDto(
    Guid GameId,
    string GameName,
    IReadOnlyList<CriterionStatItemDto> Criteria
);

public record CriterionStatItemDto(
    string CriterionName,
    bool IsNegative,
    bool HasResults,
    int? MinScore,
    IReadOnlyList<CriterionPlayerRecordDto> MinScorePlayers,
    int? MaxScore,
    IReadOnlyList<CriterionPlayerRecordDto> MaxScorePlayers
);

public record CriterionPlayerRecordDto(
    Guid PlayerId,
    string PlayerName,
    bool IsPlayerDeleted
);