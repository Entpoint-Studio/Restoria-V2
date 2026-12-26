using UnityEngine;
using DG.Tweening;

public class ArtefactPieceMoveState : ArtefactPieceBaseState
{
    private readonly Transform targetTransform;
    private Sequence moveSequence;
    private bool hasCompleted;

    public ArtefactPieceMoveState(ArtefactPieceStateMachine stateMachine, Transform targetPos) : base(stateMachine)
    {
        targetTransform = targetPos;
    }

    public override void Enter()
    {
        stateMachine.state = ArtefactPieceState.Move;
        hasCompleted = false;
        moveSequence = DOTween.Sequence();

        moveSequence.Join(stateMachine.transform.DOMove(targetTransform.position, stateMachine.moveDuration).SetEase(Ease.OutBack));
        moveSequence.Join(stateMachine.transform.DORotateQuaternion(targetTransform.rotation, stateMachine.moveDuration).SetEase(Ease.OutBack));

        moveSequence.OnComplete(() =>
        {
            hasCompleted = true;
            stateMachine.SwitchState(new ArtefactPieceAssembledState(stateMachine));
        });
    }

    public override void Tick(float deltaTime) { }
    public override void Exit()
    {
        moveSequence?.Kill();
        if (!hasCompleted)
        {
            AssembleEvents.OnAssembleFinished?.Invoke();
        }
    }
}