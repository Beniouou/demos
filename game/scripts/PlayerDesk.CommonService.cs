using System.Linq;
using Demos.Application;
using Demos.Domain.Economy;

namespace Demos.Game;

/// <summary>Le Service commun (27 décembre 2026) : préparer la loi, choisir le surplus de production publique.</summary>
public sealed partial class PlayerDesk
{
    private const string CommonServiceTemplate = "service-commun-commune";

    /// <summary>Raccourci de Économie → Service commun : un brouillon de la loi, avec ses deux briques, au niveau choisi.</summary>
    public DeskAnswer DraftCommonService(string levelId)
    {
        var answer = DraftFromTemplate(CommonServiceTemplate, levelId);
        return answer.Id is null ? answer
            : answer with { Message = $"Brouillon créé : Service commun ({World.Structures[levelId].Name}). Votez-le dans Politique → Éditeur de lois." };
    }

    /// <summary>Le surplus de production du public, en plus des besoins (0,1 = +10 %) ; les postes suivent au 1er du mois.</summary>
    public string SetCommonServiceSurplus(string payerId, double surplus)
    {
        World.SetCommonServiceSurplus(payerId, surplus);
        return $"Surplus : {CommonServiceText.Surplus(World.CommonServiceSurplusOf(payerId))}. Les postes publics suivront {NextEnactmentDay()}.";
    }

    /// <summary>Vrai si les postes de ce bâtiment suivent les besoins du Service commun.</summary>
    private bool FollowsNeeds(Demos.Domain.Politics.Structure building) => building.Rules.CommonService
        && CommonService.FollowsNeeds(building, World.Products.ToDictionary(p => p.Id));
}
