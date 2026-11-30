namespace Demos.Game;

/// <summary>Les décisions du joueur dans les trois actes (Athanor, choix et renoncement du Grand Œuvre).</summary>
public sealed partial class PlayerDesk
{
    /// <summary>Répond à la question en cours de l'Athanor.</summary>
    public string AnswerQuestion(string answerId) =>
        Simulation.AnswerQuestion(answerId) is { } problem ? $"Réponse impossible : {problem}." : "Votre réponse est notée. Choisissez son épreuve.";

    /// <summary>Choisit l'épreuve de la réponse donnée.</summary>
    public string ChooseTrial(string trialId) =>
        Simulation.ChooseTrial(trialId) is { } problem ? $"Épreuve impossible : {problem}." : "L'épreuve commence : la question suivante viendra quand elle sera faite.";

    /// <summary>Choisit le Grand Œuvre parmi ceux que les voix proposent.</summary>
    public string ChooseGreatWork(string workId) =>
        Simulation.ChooseGreatWork(workId) is { } problem ? $"Choix impossible : {problem}." : "L'œuvre au rouge commence : le chantier du Grand Œuvre est ouvert.";

    /// <summary>Renonce au Grand Œuvre en chantier.</summary>
    public string RenounceGreatWork() =>
        Simulation.RenounceGreatWork() is { } problem ? $"Renoncement impossible : {problem}." : "Le Grand Œuvre est abandonné : ce qui est bâti reste en ruine.";
}
