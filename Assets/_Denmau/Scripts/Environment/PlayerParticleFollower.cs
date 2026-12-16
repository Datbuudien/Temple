using UnityEngine;

// Giu cum la luot tren san quanh nguoi choi -> chi can vai chuc hat ma di dau trong san cung thay, thay vi rai kin khuon vien.
// He hat phai de Simulation Space = World (hat khong chay theo nguoi) va bat Prewarm.
// Vao noi that den thi tat: trong nha khong co gio thoi la
public class PlayerParticleFollower : MonoBehaviour
{
    [SerializeField] private ParticleSystem[] systems;
    [Tooltip("XR Origin: goc nam o chan nguoi choi.")]
    [SerializeField] private Transform player;
    [Tooltip("Vung trong nha (toa do the gioi): nguoi choi o trong day thi tat la.")]
    [SerializeField] private Bounds indoorArea;
    [Tooltip("Nguoi choi nhay xa hon muc nay trong 1 frame (m) = teleport: tao lai hat ngay tai cho moi.")]
    [Min(0.1f)]
    [SerializeField] private float teleportDistance = 2f;

    private bool isIndoors;

    void Awake()
    {
        if (systems == null || systems.Length == 0 || player == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(PlayerParticleFollower)} on '{name}' needs Systems and Player assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
    }

    void LateUpdate()
    {
        Vector3 position = player.position;
        float sqrDistance = (position - transform.position).sqrMagnitude;
        transform.position = position;

        bool wasIndoors = isIndoors;
        isIndoors = indoorArea.Contains(position);
        if (isIndoors)
        {
            if (!wasIndoors)
            {
                StopSystems();
            }

            return;
        }

        if (wasIndoors || sqrDistance > teleportDistance * teleportDistance)
        {
            RestartSystems();
        }
    }

    // Prewarm chi chay khi Play tu trang thai dung han va trong -> hat co san ngay sau khi teleport
    private void RestartSystems()
    {
        StopSystems();
        foreach (ParticleSystem system in systems)
        {
            if (system != null)
            {
                system.Play(true);
            }
        }
    }

    private void StopSystems()
    {
        foreach (ParticleSystem system in systems)
        {
            if (system != null)
            {
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
