export interface ListSummary {
  id: string;
  name: string;
  itemCount: number;
  doneCount: number;
}

export interface Item {
  id: string;
  title: string;
  dueDate: string | null;
  assignee: string | null;
  isDone: boolean;
  completedAt: string | null;
  isOverdue: boolean;
}

export interface ListDetails {
  id: string;
  name: string;
  items: Item[];
}

export interface NewItem {
  title: string;
  dueDate: string | null;
  assignee: string | null;
}
