import {
  Activity,
  Boxes,
  Briefcase,
  Inbox,
  ClipboardList,
  FileSearch,
  LayoutDashboard,
  LockKeyhole,
  Package,
  Receipt,
  KeyRound,
  Shield,
  ShieldCheck,
  Settings,
  Sparkles,
  UserRound,
  UsersRound,
  type LucideIcon,
} from "lucide-react";

export const iconMap: Record<string, LucideIcon> = {
  activity: Activity,
  audit: ClipboardList,
  box: Boxes,
  briefcase: Briefcase,
  inbox: Inbox,
  dashboard: LayoutDashboard,
  "layout-dashboard": LayoutDashboard,
  "clipboard-list": ClipboardList,
  key: KeyRound,
  lock: LockKeyhole,
  package: Package,
  receipt: Receipt,
  permission: ShieldCheck,
  report: FileSearch,
  role: Shield,
  shield: Shield,
  settings: Settings,
  sparkles: Sparkles,
  user: UserRound,
  users: UsersRound,
};

export function getModuleIcon(icon: string | null): LucideIcon {
  return icon ? (iconMap[icon.toLowerCase()] ?? Boxes) : Boxes;
}
