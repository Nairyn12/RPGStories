namespace Game.RPG
{
    public interface IModalWindow
    {
        ModalType Type { get; }
        ModalCategory Category { get; }
        bool IsOpen { get; }

        void OnModalShow();
        void OnModalHide();
    }
}