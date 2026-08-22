using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GrassInteractor : MonoBehaviour
{
    [Header("Interacting")]
    public float radius = 1.5f;        // 互动半径
    public float strength = 1f;        // 互动强度
    public float bendAmount = 0.6f;    // 倒伏程度（0~1）

    [Header("Stete")]
    public Vector3 previousPosition;   // 上一帧位置
    public Vector3 currentPosition;    // 当前位置

    // 计算移动速度
    public Vector3 Velocity => currentPosition - previousPosition;

    void Start()
    {
        EnsureRegistered();
    }


    private void LateUpdate()
    {
        RecodePositon();
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
        currentPosition = transform.position;
        RegistDateToManager();
    }

    private void OnDisable()
    {
        UnregistFromManager();
    }

    void Update()
    {
        
    }

    private void RegistDateToManager()
    {
        // 挂载时注册到管理器
        if (GrassInteractionManager.Instance != null)
            GrassInteractionManager.Instance.RegisterInteractor(this);
    }

    private void UnregistFromManager()
    {
        // 卸载时从管理器移除
        if (GrassInteractionManager.Instance != null)
            GrassInteractionManager.Instance.UnregisterInteractor(this);
    }

    private void RecodePositon()
    {
        // 记录位置
        previousPosition = currentPosition;
        currentPosition = transform.position;
    }

    private void EnsureRegistered()
    {
        if (GrassInteractionManager.Instance != null)
            GrassInteractionManager.Instance.RegisterInteractor(this);
    }

}
