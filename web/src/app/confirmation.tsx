import { tr } from "./language";
import { useId, useLayoutEffect, useRef, useState } from "react";
import {
  Archive,
  CreditCard,
  ClipboardCheck,
  RotateCcw,
  ShoppingCart,
  Truck,
  Wallet,
  Undo2,
  X,
} from "lucide-react";

const icons = {
  card: CreditCard,
  reset: RotateCcw,
  leave: ShoppingCart,
  refund: Undo2,
  archive: Archive,
  purchase: Truck,
  cash: Wallet,
  count: ClipboardCheck,
  staff: ClipboardCheck,
};
type Question = {
  kind: keyof typeof icons;
  title: string;
  description: string;
  label: string;
  accept: () => void;
};

export function useConfirmation() {
  const [question, ask] = useState<Question | null>(null);
  const modal = useRef<HTMLDialogElement>(null);
  const id = useId();
  useLayoutEffect(() => {
    const node = modal.current;
    if (!node) return;
    node.showModal();
    node.querySelector<HTMLButtonElement>(".decision-cancel")?.focus();
    return () => node.close();
  }, [question]);

  if (!question) return { ask, dialog: null };
  const Icon = icons[question.kind];
  function dismiss() {
    modal.current?.close();
    ask(null);
  }
  const dialog = (
    <dialog
      ref={modal}
      className="decision"
      dir={tr("rtl", "ltr")}
      aria-labelledby={id}
      aria-describedby={id + "-body"}
      onCancel={(event) => {
        event.preventDefault();
        dismiss();
      }}
      onClick={(event) => {
        if (event.target === event.currentTarget) dismiss();
      }}
    >
      <div className="decision-body">
        <div className="flex items-center justify-between">
          <span className="decision-icon">
            <Icon size={26} aria-hidden />
          </span>
          <button
            type="button"
            className="decision-close"
            aria-label={tr("إغلاق", "Close")}
            onClick={dismiss}
          >
            <X size={20} />
          </button>
        </div>
        <h2 id={id}>{question.title}</h2>
        <p id={id + "-body"}>{question.description}</p>
        <div className="decision-actions">
          <button
            type="button"
            className="decision-accept"
            onClick={() => {
              dismiss();
              question.accept();
            }}
          >
            {question.label}
          </button>
          <button type="button" className="decision-cancel" onClick={dismiss}>
            {tr("إلغاء", "Cancel")}
          </button>
        </div>
      </div>
    </dialog>
  );
  return { ask, dialog };
}
