using UnityEngine;

public class ResetTriggerOnExit : StateMachineBehaviour
{
    public string triggerName = "Attack";

    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        animator.ResetTrigger(triggerName);
    }
}
