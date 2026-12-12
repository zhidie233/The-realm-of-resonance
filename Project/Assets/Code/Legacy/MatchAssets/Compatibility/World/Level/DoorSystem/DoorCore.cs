using UnityEngine;
namespace Resonance.World
{
    public abstract class DoorCore : MonoBehaviour
    {
        [SerializeField]private State _doorState = State.Close;
        public State DoorState
        {
            get => _doorState;
            set => _doorState = value;
        }

        private int _doorId = -1;
        public int DoorID
        {
            get => _doorId;
            set => _doorId = value;
        }
        public abstract void SetDoorState(State newState);
        public abstract void SetDoorStateInstantly(State newState);
        public abstract void OnUpdateDoor();

        public enum State
        {
            Close,
            OpenToOutside,
            OpenToInside        
        }
    }
}
