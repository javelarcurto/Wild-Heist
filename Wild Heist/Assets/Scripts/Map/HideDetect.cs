using UnityEngine;

public class HideDetect : MonoBehaviour
{
    public SpriteRenderer[] sprites = new SpriteRenderer[5];
    [SerializeField] private string promptMessage = "Hide";

        public string PromptMessage
    {
        get => promptMessage;
        set => promptMessage = value;
    }

        public virtual string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public static Collider boxCollider{ get; private set;}

        private bool inTrigger;

        void Start()
        {
                boxCollider = GetComponent<Collider>();
        }
        public void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.CompareTag("Player"))
            {
             //   boxCollider.enabled = false;
            }

            if (other.gameObject.name =="JaguarPrefab(Clone)")
            {
             //   boxCollider.enabled = false;
            }
            else if (other.gameObject.name =="ParrotPrefab(Clone)")
            {
             //   boxCollider.enabled = false;
            }
            else if (other.gameObject.name =="OpossumPrefab(Clone)")
            {
             //   boxCollider.enabled = false;
            } 
            else if (other.gameObject.name =="AnteaterPrefab(Clone)")
            {
             //   boxCollider.enabled = false;
            }
        }
            
        public void OnTriggerExit(Collider other)
        {
            if (other.gameObject.CompareTag("Player"))
            {
                boxCollider.enabled = true;
            }
        }
}
