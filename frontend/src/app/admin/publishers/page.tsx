import { NamedCrud } from "@/components/NamedCrud";

export default function Page() {
  return <NamedCrud title="Nhà xuất bản" path="publishers" columns={[{ key: "name", label: "Tên" }]}
    fields={[{ name: "name", label: "Tên", required: true }]} />;
}
