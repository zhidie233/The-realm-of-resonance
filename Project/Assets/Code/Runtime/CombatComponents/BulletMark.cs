using UnityEngine;
namespace Resonance.Combat
{

    public class BulletMark : MonoBehaviour
    {
        public Renderer meshRender;

        private Transform defaultParent;
        private Transform pendingParent;

        private Transform _transform;
        public Transform Transform
        {
            get
            {
                if (_transform == null) _transform = transform;
                return _transform;
            }
        }

        private GameObject _gameObject;
        public GameObject ThisGameObject
        {
            get
            {
                if (_gameObject == null) _gameObject = gameObject;
                return _gameObject;
            }
        }

        public BulletMark Init(Transform parent)
        {
            defaultParent = parent;
            Transform.parent = defaultParent;
            ThisGameObject.SetActive(false);
            return this;
        }

        public BulletMark SetDecalMaterial(Material mat)
        {
            if (ThisGameObject != null && !ThisGameObject.activeSelf) ThisGameObject.SetActive(true);

            meshRender.sharedMaterial = mat;
            return this;
        }
        public BulletMark SetToHit(RaycastHit hit, bool asPendingParent = false) =>
            SetToHit(hit.point, hit.normal, hit.transform, asPendingParent);

        public BulletMark SetToHit(Vector3 point, Vector3 normal, Transform surface, bool asPendingParent = false)
        {
            Transform.position = point;
            Transform.rotation = Quaternion.LookRotation(-normal);

            if (asPendingParent) pendingParent = surface;
            else Transform.parent = surface;

            return this;
        }
        public BulletMark SetScaleVariation(Vector3 scaleBase, Vector2 Range)
        {
            if(pendingParent != null) Transform.parent = null;
            Transform.localScale = scaleBase * Random.Range(Range.x, Range.y);
            if (pendingParent != null)
            {
                Transform.SetParent(pendingParent);
                pendingParent = null;
            }

            return this;
        }
        public void BackToOrigin()
        {
            Transform.parent = defaultParent;
            ThisGameObject.SetActive(false);
        }
    }
}
