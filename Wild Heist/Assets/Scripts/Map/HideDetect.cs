using UnityEngine;

public class HideDetect : MonoBehaviour
{
    public Sprite[] sprites = new Sprite[5];

    public SpriteRenderer render;
    [SerializeField] private string promptMessage = "Hide";

        public void Awake()
        {
                render.sprite = sprites[0];
        }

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
                render.sprite = sprites[1];
            }
            else if (other.gameObject.name =="ParrotPrefab(Clone)")
            {
                render.sprite = sprites[2];
            }
            else if (other.gameObject.name =="OpossumPrefab(Clone)")
            {
                render.sprite = sprites[3];   
            } 
            else if (other.gameObject.name =="AnteaterPrefab(Clone)")
            {
                render.sprite = sprites[4];
            }
        }
            
        public void OnTriggerExit(Collider other)
        {
            if (other.gameObject.CompareTag("Player"))
            {
                boxCollider.enabled = true;
            }
            if (other.gameObject.name =="JaguarPrefab(Clone)" || other.gameObject.name =="AnteaterPrefab(Clone)" || other.gameObject.name =="OpossumPrefab(Clone)" || other.gameObject.name =="ParrotPrefab(Clone)")
            {
                render.sprite = sprites[0];
            }
        }
}
