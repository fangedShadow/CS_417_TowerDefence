namespace TowerDefence.Battlefield
{
    public interface IFactionLessons
    {
        void BeginTutorial(bool replay);
        void ShowTutorial();
        bool NextTutorial();
        void BackTutorial();
        void TutorialBuilt(PlacedStructure structure);
        void ShowHelp();
    }
}
