namespace Game.RPG
{
    public interface IModalWindow
    {
        ModalType Type { get; }
        ModalCategory Category { get; }
        bool IsOpen { get; }
        UnityEngine.GameObject FocusRoot => null;

        void OnModalShow();
        void OnModalHide();
    }
}